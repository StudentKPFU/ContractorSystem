using System.Net.Http.Headers;
using FileStorageService.Application.Abstractions;
using FileStorageService.Application.Options;
using FileStorageService.Application.Uploads;
using FileStorageService.Domain.Uploads;
using FileStorageService.Infrastructure.Persistence;
using FileStorageService.Infrastructure.Storage;
using FileStorageService.Infrastructure.Uploads;
using Integration.Tests.Fixtures;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Minio;
using Xunit;

namespace Integration.Tests.Files;

/// <summary>
/// A-01: выдача временной ссылки на загрузку и реальная загрузка в MinIO.
/// </summary>
/// <remarks>
/// Проверяется весь путь: сессия сохраняется, подписанный URL принимает PUT, объект появляется
/// в бакете с заявленным размером и типом.
/// </remarks>
[Collection(FileStorageCollection.Name)]
public sealed class UploadUrlTests(PostgresFixture postgres, MinioFixture minio) : IAsyncLifetime
{
    private static readonly TimeSpan UploadLifetime = TimeSpan.FromMinutes(15);

    private readonly Guid _ownerId = Guid.CreateVersion7();

    private FileStorageDbContext _dbContext = default!;
    private MinioObjectStorage _objectStorage = default!;
    private CreateUploadHandler _handler = default!;

    /// <inheritdoc />
    public async Task InitializeAsync()
    {
        var connectionString = await PostgresDatabase.CreateAsync(
            postgres.ConnectionString,
            $"filestorage_upload_{Guid.NewGuid():N}",
            CancellationToken.None);

        _dbContext = new FileStorageDbContext(
            new DbContextOptionsBuilder<FileStorageDbContext>()
                .UseNpgsql(connectionString)
                .Options);

        await _dbContext.Database.MigrateAsync();

        var minioClient = new MinioClient()
            .WithEndpoint(minio.Endpoint)
            .WithCredentials(MinioFixture.AccessKey, MinioFixture.SecretKey)
            .WithSSL(false)
            .Build();

        var minioOptions = Options.Create(new MinioOptions
        {
            Endpoint = minio.Endpoint,
            AccessKey = MinioFixture.AccessKey,
            SecretKey = MinioFixture.SecretKey,
            Bucket = MinioFixture.Bucket,
            UploadUrlLifetime = UploadLifetime,
            ViewUrlLifetime = TimeSpan.FromMinutes(5),
        });

        _objectStorage = new MinioObjectStorage(minioClient, minioOptions);

        _handler = new CreateUploadHandler(
            _dbContext,
            _objectStorage,
            new FakeCurrentUser(_ownerId),
            Options.Create(new FileStorageOptions()),
            minioOptions,
            NullLogger<CreateUploadHandler>.Instance);
    }

    /// <inheritdoc />
    public async Task DisposeAsync() => await _dbContext.DisposeAsync();

    [Fact]
    public async Task CreateUpload_ReturnsUrlAndPersistsSession()
    {
        var result = await _handler.HandleAsync(
            new CreateUploadCommand("ReportPhoto", "image/jpeg", 1024),
            CancellationToken.None);

        Assert.NotEqual(Guid.Empty, result.UploadSessionId);
        Assert.Equal(10 * 1024 * 1024, result.MaxSizeBytes);
        Assert.True(result.ExpiresAt > DateTimeOffset.UtcNow.AddMinutes(14));

        var session = await _dbContext.UploadSessions
            .AsNoTracking()
            .SingleAsync(item => item.Id == result.UploadSessionId);

        Assert.Equal(UploadSessionStatus.Issued, session.Status);
        Assert.Equal(_ownerId, session.OwnerId);
        Assert.Equal("image/jpeg", session.DeclaredContentType);
        Assert.Equal(1024, session.DeclaredSizeBytes);
        Assert.StartsWith(_ownerId.ToString("D"), session.ObjectKey, StringComparison.Ordinal);
        Assert.EndsWith(".jpg", session.ObjectKey, StringComparison.Ordinal);
        Assert.Equal(session.ExpiresAt, result.ExpiresAt);
        Assert.Equal(session.IssuedAt + UploadLifetime, session.ExpiresAt);
    }

    [Fact]
    public async Task PresignedUrl_AcceptsPutAndObjectAppearsInBucket()
    {
        var result = await _handler.HandleAsync(
            new CreateUploadCommand("ReportPhoto", "image/png", 2048),
            CancellationToken.None);

        var session = await _dbContext.UploadSessions
            .AsNoTracking()
            .SingleAsync(item => item.Id == result.UploadSessionId);

        using var httpClient = new HttpClient();
        using var content = new ByteArrayContent(new byte[2048]);
        content.Headers.ContentType = new MediaTypeHeaderValue("image/png");

        using var response = await httpClient.PutAsync(result.UploadUrl, content);

        Assert.True(
            response.IsSuccessStatusCode,
            $"PUT по подписанной ссылке вернул {(int)response.StatusCode}: {await response.Content.ReadAsStringAsync()}");

        var stored = await _objectStorage.StatAsync(session.ObjectKey, CancellationToken.None);

        Assert.NotNull(stored);
        Assert.Equal(2048, stored.SizeBytes);
        Assert.Equal("image/png", stored.ContentType);
    }

    [Theory]
    [InlineData("text/plain")]
    [InlineData("image/svg+xml")]
    public async Task CreateUpload_WithDisallowedContentType_Throws(string contentType)
    {
        await Assert.ThrowsAsync<InvalidUploadRequestException>(
            () => _handler.HandleAsync(
                new CreateUploadCommand("ReportPhoto", contentType, 1024),
                CancellationToken.None));

        Assert.Equal(0, await _dbContext.UploadSessions.CountAsync());
    }

    [Fact]
    public async Task CreateUpload_WithOversizedFile_Throws()
    {
        await Assert.ThrowsAsync<InvalidUploadRequestException>(
            () => _handler.HandleAsync(
                new CreateUploadCommand("ReportPhoto", "image/jpeg", 10 * 1024 * 1024 + 1),
                CancellationToken.None));
    }

    [Fact]
    public async Task CreateUpload_WithUnknownKind_Throws()
    {
        await Assert.ThrowsAsync<InvalidUploadRequestException>(
            () => _handler.HandleAsync(
                new CreateUploadCommand("Video", "image/jpeg", 1024),
                CancellationToken.None));
    }

    [Fact]
    public async Task CreateUpload_WithoutUser_Throws()
    {
        var handler = new CreateUploadHandler(
            _dbContext,
            _objectStorage,
            new FakeCurrentUser(Guid.Empty),
            Options.Create(new FileStorageOptions()),
            Options.Create(new MinioOptions { UploadUrlLifetime = UploadLifetime }),
            NullLogger<CreateUploadHandler>.Instance);

        await Assert.ThrowsAsync<InvalidUploadRequestException>(
            () => handler.HandleAsync(
                new CreateUploadCommand("ReportPhoto", "image/jpeg", 1024),
                CancellationToken.None));
    }

    private sealed class FakeCurrentUser(Guid userId) : ICurrentUser
    {
        public Guid UserId { get; } = userId;

        public Guid? OrganizationId => null;

        public IReadOnlyCollection<string> Roles => [];
    }
}
