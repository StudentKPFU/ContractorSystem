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
/// A-01: выдача presigned POST-политики с точным размером и реальная загрузка в MinIO.
/// </summary>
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
            UploadPolicyLifetime = UploadLifetime,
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
    public async Task CreateUpload_ReturnsPostPolicyAndPersistsSession()
    {
        var result = await _handler.HandleAsync(
            new CreateUploadCommand("ReportPhoto", "image/jpeg", 1024),
            CancellationToken.None);

        Assert.NotEqual(Guid.Empty, result.UploadSessionId);
        Assert.Equal(10 * 1024 * 1024, result.MaxSizeBytes);
        Assert.True(result.ExpiresAt > DateTimeOffset.UtcNow.AddMinutes(14));

        Assert.NotNull(result.Upload.Url);
        Assert.True(
            result.Upload.Fields.Keys.Any(name => name.Equals("policy", StringComparison.OrdinalIgnoreCase)),
            "В форме нет поля policy.");
        Assert.True(
            result.Upload.Fields.Keys.Any(name => name.Equals("x-amz-signature", StringComparison.OrdinalIgnoreCase)),
            "В форме нет подписи x-amz-signature.");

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
    public async Task PostPolicy_AcceptsExactSizeAndObjectAppearsInBucket()
    {
        var bytes = SampleBytes(2048);
        var result = await _handler.HandleAsync(
            new CreateUploadCommand("ReportPhoto", "image/png", bytes.Length),
            CancellationToken.None);

        var session = await _dbContext.UploadSessions
            .AsNoTracking()
            .SingleAsync(item => item.Id == result.UploadSessionId);

        using var response = await UploadFormClient.PostAsync(result.Upload, bytes, "image/png");

        Assert.True(
            response.IsSuccessStatusCode,
            $"POST по политике вернул {(int)response.StatusCode}: {await response.Content.ReadAsStringAsync()}");

        var stored = await _objectStorage.StatAsync(session.ObjectKey, CancellationToken.None);

        Assert.NotNull(stored);
        Assert.Equal(2048, stored.SizeBytes);
        Assert.Equal("image/png", stored.ContentType);
    }

    [Fact]
    public async Task PostPolicy_WithOversizedFile_IsRejected()
    {
        var result = await _handler.HandleAsync(
            new CreateUploadCommand("ReportPhoto", "image/jpeg", 1024),
            CancellationToken.None);

        var session = await _dbContext.UploadSessions
            .AsNoTracking()
            .SingleAsync(item => item.Id == result.UploadSessionId);

        using var response = await UploadFormClient.PostAsync(result.Upload, SampleBytes(2048), "image/jpeg");

        Assert.False(response.IsSuccessStatusCode, "Политика не должна принимать файл больше заявленного.");
        Assert.Null(await _objectStorage.StatAsync(session.ObjectKey, CancellationToken.None));
    }

    [Fact]
    public async Task PostPolicy_WithWrongContentType_IsRejected()
    {
        var result = await _handler.HandleAsync(
            new CreateUploadCommand("ReportPhoto", "image/png", 1024),
            CancellationToken.None);

        var session = await _dbContext.UploadSessions
            .AsNoTracking()
            .SingleAsync(item => item.Id == result.UploadSessionId);

        using var response = await UploadFormClient.PostAsync(
            result.Upload,
            SampleBytes(1024),
            "text/plain",
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                ["Content-Type"] = "text/plain",
            });

        Assert.False(response.IsSuccessStatusCode, "Политика не должна принимать другой Content-Type.");
        Assert.Null(await _objectStorage.StatAsync(session.ObjectKey, CancellationToken.None));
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
            Options.Create(new MinioOptions { UploadPolicyLifetime = UploadLifetime }),
            NullLogger<CreateUploadHandler>.Instance);

        await Assert.ThrowsAsync<InvalidUploadRequestException>(
            () => handler.HandleAsync(
                new CreateUploadCommand("ReportPhoto", "image/jpeg", 1024),
                CancellationToken.None));
    }

    private static byte[] SampleBytes(int sizeBytes)
        => [.. Enumerable.Range(0, sizeBytes).Select(index => (byte)(index % 251))];
}
