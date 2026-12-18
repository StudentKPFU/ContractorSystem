using FileStorageService.Application.Abstractions;
using FileStorageService.Application.Options;
using FileStorageService.Application.Uploads;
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
/// Квоты на загрузку: 10 активных сессий и 100 МиБ подтверждённых вложений для жителя.
/// </summary>
/// <remarks>
/// Сотрудники, загружающие фото и акты к отчётам, квотами не ограничены.
/// </remarks>
[Collection(FileStorageCollection.Name)]
public sealed class UploadQuotaTests(PostgresFixture postgres, MinioFixture minio) : IAsyncLifetime
{
    private static readonly TimeSpan UploadLifetime = TimeSpan.FromMinutes(15);

    private readonly Guid _ownerId = Guid.CreateVersion7();

    private FileStorageDbContext _dbContext = default!;
    private MinioObjectStorage _objectStorage = default!;
    private MinioOptions _minioOptions = default!;

    /// <inheritdoc />
    public async Task InitializeAsync()
    {
        var connectionString = await PostgresDatabase.CreateAsync(
            postgres.ConnectionString,
            $"filestorage_quota_{Guid.NewGuid():N}",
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

        _minioOptions = new MinioOptions
        {
            Endpoint = minio.Endpoint,
            AccessKey = MinioFixture.AccessKey,
            SecretKey = MinioFixture.SecretKey,
            Bucket = MinioFixture.Bucket,
            UploadPolicyLifetime = UploadLifetime,
            ViewUrlLifetime = TimeSpan.FromMinutes(5),
        };

        _objectStorage = new MinioObjectStorage(minioClient, Options.Create(_minioOptions));
    }

    /// <inheritdoc />
    public async Task DisposeAsync() => await _dbContext.DisposeAsync();

    [Fact]
    public async Task Resident_WithMaxActiveSessions_ThrowsQuota()
    {
        var options = new FileStorageOptions
        {
            MaxActiveUploadSessionsPerUser = 1,
            MaxStoredBytesPerUser = 10 * 1024 * 1024,
        };
        var user = new FakeCurrentUser(_ownerId);
        var handler = CreateUploadHandler(options, user);

        await handler.HandleAsync(
            new CreateUploadCommand("ReportPhoto", "image/jpeg", 1024),
            CancellationToken.None);

        await Assert.ThrowsAsync<UploadQuotaExceededException>(
            () => handler.HandleAsync(
                new CreateUploadCommand("ReportPhoto", "image/jpeg", 1024),
                CancellationToken.None));

        Assert.Equal(1, await _dbContext.UploadSessions.CountAsync());
    }

    [Fact]
    public async Task Staff_IsExemptFromActiveSessionQuota()
    {
        var options = new FileStorageOptions
        {
            MaxActiveUploadSessionsPerUser = 1,
            MaxStoredBytesPerUser = 10 * 1024 * 1024,
        };
        var user = new FakeCurrentUser(_ownerId) { Roles = ["Dispatcher"] };
        var handler = CreateUploadHandler(options, user);

        var first = await handler.HandleAsync(
            new CreateUploadCommand("ActPhoto", "image/jpeg", 1024),
            CancellationToken.None);
        var second = await handler.HandleAsync(
            new CreateUploadCommand("ActPhoto", "image/jpeg", 1024),
            CancellationToken.None);

        Assert.NotEqual(first.UploadSessionId, second.UploadSessionId);
        Assert.Equal(2, await _dbContext.UploadSessions.CountAsync());
    }

    [Fact]
    public async Task Resident_WithStoredBytesQuotaExceeded_ThrowsQuota()
    {
        var options = new FileStorageOptions
        {
            MaxActiveUploadSessionsPerUser = 10,
            MaxStoredBytesPerUser = 1024,
        };
        var user = new FakeCurrentUser(_ownerId);

        var createHandler = CreateUploadHandler(options, user);
        var confirmHandler = CreateConfirmHandler(options, user);

        var bytes = SampleBytes(1024);
        var upload = await createHandler.HandleAsync(
            new CreateUploadCommand("ReportPhoto", "image/jpeg", bytes.Length),
            CancellationToken.None);

        using var postResponse = await UploadFormClient.PostAsync(upload.Upload, bytes, "image/jpeg");
        Assert.True(postResponse.IsSuccessStatusCode);

        await confirmHandler.HandleAsync(upload.UploadSessionId, CancellationToken.None);

        await Assert.ThrowsAsync<UploadQuotaExceededException>(
            () => createHandler.HandleAsync(
                new CreateUploadCommand("ReportPhoto", "image/jpeg", 1),
                CancellationToken.None));
    }

    private CreateUploadHandler CreateUploadHandler(FileStorageOptions options, FakeCurrentUser user)
        => new(
            _dbContext,
            _objectStorage,
            user,
            Options.Create(options),
            Options.Create(_minioOptions),
            NullLogger<CreateUploadHandler>.Instance);

    private ConfirmUploadHandler CreateConfirmHandler(FileStorageOptions options, FakeCurrentUser user)
        => new(
            _dbContext,
            _objectStorage,
            user,
            Options.Create(options),
            Options.Create(_minioOptions),
            new Contracts.Messaging.Outbox.OutboxWriter(_dbContext),
            NullLogger<ConfirmUploadHandler>.Instance);

    private static byte[] SampleBytes(int sizeBytes)
        => [.. Enumerable.Range(0, sizeBytes).Select(index => (byte)(index % 251))];
}
