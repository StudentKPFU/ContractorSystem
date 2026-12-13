using Contracts.Messaging.Outbox;
using FileStorageService.Application.Options;
using FileStorageService.Application.Storage;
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
/// Очистка незавершённых загрузок: объекты удаляются, сессии становятся <c>Expired</c>.
/// </summary>
[Collection(FileStorageCollection.Name)]
public sealed class CleanupExpiredUploadsTests(PostgresFixture postgres, MinioFixture minio) : IAsyncLifetime
{
    private static readonly TimeSpan UploadLifetime = TimeSpan.FromMinutes(15);

    private readonly Guid _ownerId = Guid.CreateVersion7();

    private FileStorageDbContext _dbContext = default!;
    private MinioObjectStorage _objectStorage = default!;
    private CreateUploadHandler _createHandler = default!;
    private ConfirmUploadHandler _confirmHandler = default!;
    private CleanupExpiredUploadsHandler _cleanupHandler = default!;
    private FileStorageOptions _options = default!;

    /// <inheritdoc />
    public async Task InitializeAsync()
    {
        var connectionString = await PostgresDatabase.CreateAsync(
            postgres.ConnectionString,
            $"filestorage_cleanup_{Guid.NewGuid():N}",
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

        _options = new FileStorageOptions
        {
            CleanupGracePeriod = TimeSpan.Zero,
            CleanupBatchSize = 50,
        };

        var user = new FakeCurrentUser(_ownerId);

        _createHandler = new CreateUploadHandler(
            _dbContext,
            _objectStorage,
            user,
            Options.Create(_options),
            minioOptions,
            NullLogger<CreateUploadHandler>.Instance);

        _confirmHandler = new ConfirmUploadHandler(
            _dbContext,
            _objectStorage,
            user,
            Options.Create(_options),
            minioOptions,
            new OutboxWriter(_dbContext),
            NullLogger<ConfirmUploadHandler>.Instance);

        _cleanupHandler = new CleanupExpiredUploadsHandler(
            _dbContext,
            _objectStorage,
            Options.Create(_options),
            NullLogger<CleanupExpiredUploadsHandler>.Instance);
    }

    /// <inheritdoc />
    public async Task DisposeAsync() => await _dbContext.DisposeAsync();

    [Fact]
    public async Task ExpiredSession_ObjectIsDeletedAndSessionExpired()
    {
        var upload = await CreateUnconfirmedUploadAsync(SampleBytes(512));

        await ExpireAsync(upload.UploadSessionId);

        var result = await _cleanupHandler.HandleAsync(CancellationToken.None);

        Assert.Equal(1, result.Expired);
        Assert.Equal(0, result.Failed);

        var session = await _dbContext.UploadSessions
            .AsNoTracking()
            .SingleAsync(item => item.Id == upload.UploadSessionId);

        Assert.Equal(UploadSessionStatus.Expired, session.Status);
        Assert.Null(await _objectStorage.StatAsync(session.ObjectKey, CancellationToken.None));
    }

    [Fact]
    public async Task ActiveSession_IsNotTouched()
    {
        var upload = await CreateUnconfirmedUploadAsync(SampleBytes(512));

        var result = await _cleanupHandler.HandleAsync(CancellationToken.None);

        Assert.Equal(0, result.Expired);

        var session = await _dbContext.UploadSessions
            .AsNoTracking()
            .SingleAsync(item => item.Id == upload.UploadSessionId);

        Assert.Equal(UploadSessionStatus.Issued, session.Status);
        Assert.NotNull(await _objectStorage.StatAsync(session.ObjectKey, CancellationToken.None));
    }

    [Fact]
    public async Task ConfirmedAttachment_IsNotTouched()
    {
        var bytes = SampleBytes(512);
        var upload = await CreateUnconfirmedUploadAsync(bytes);

        await _confirmHandler.HandleAsync(upload.UploadSessionId, CancellationToken.None);

        var result = await _cleanupHandler.HandleAsync(CancellationToken.None);

        Assert.Equal(0, result.Expired);

        var session = await _dbContext.UploadSessions
            .AsNoTracking()
            .SingleAsync(item => item.Id == upload.UploadSessionId);

        Assert.Equal(UploadSessionStatus.Uploaded, session.Status);
        Assert.Equal(1, await _dbContext.Attachments.CountAsync());
        Assert.NotNull(await _objectStorage.StatAsync(session.ObjectKey, CancellationToken.None));
    }

    [Fact]
    public async Task MultipleExpiredSessions_AreProcessedInOneBatch()
    {
        var first = await CreateUnconfirmedUploadAsync(SampleBytes(128));
        var second = await CreateUnconfirmedUploadAsync(SampleBytes(256));

        await ExpireAsync(first.UploadSessionId);
        await ExpireAsync(second.UploadSessionId);

        var result = await _cleanupHandler.HandleAsync(CancellationToken.None);

        Assert.Equal(2, result.Expired);

        foreach (var sessionId in new[] { first.UploadSessionId, second.UploadSessionId })
        {
            var session = await _dbContext.UploadSessions
                .AsNoTracking()
                .SingleAsync(item => item.Id == sessionId);

            Assert.Equal(UploadSessionStatus.Expired, session.Status);
            Assert.Null(await _objectStorage.StatAsync(session.ObjectKey, CancellationToken.None));
        }
    }

    [Fact]
    public async Task WhenDeleteFails_SessionStaysForRetry()
    {
        var upload = await CreateUnconfirmedUploadAsync(SampleBytes(128));

        await ExpireAsync(upload.UploadSessionId);

        var failingHandler = new CleanupExpiredUploadsHandler(
            _dbContext,
            new FailingDeleteStorage(_objectStorage),
            Options.Create(_options),
            NullLogger<CleanupExpiredUploadsHandler>.Instance);

        var result = await failingHandler.HandleAsync(CancellationToken.None);

        Assert.Equal(0, result.Expired);
        Assert.Equal(1, result.Failed);

        var session = await _dbContext.UploadSessions
            .AsNoTracking()
            .SingleAsync(item => item.Id == upload.UploadSessionId);

        Assert.Equal(UploadSessionStatus.Issued, session.Status);
        Assert.NotNull(await _objectStorage.StatAsync(session.ObjectKey, CancellationToken.None));
    }

    [Fact]
    public async Task RepeatedCleanup_IsIdempotent()
    {
        var upload = await CreateUnconfirmedUploadAsync(SampleBytes(128));
        await ExpireAsync(upload.UploadSessionId);

        var first = await _cleanupHandler.HandleAsync(CancellationToken.None);
        var second = await _cleanupHandler.HandleAsync(CancellationToken.None);

        Assert.Equal(1, first.Expired);
        Assert.Equal(0, second.Expired);
    }

    private async Task<CreateUploadResult> CreateUnconfirmedUploadAsync(byte[] bytes)
    {
        var upload = await _createHandler.HandleAsync(
            new CreateUploadCommand("ReportPhoto", "image/jpeg", bytes.Length),
            CancellationToken.None);

        using var response = await UploadFormClient.PostAsync(upload.Upload, bytes, "image/jpeg");

        Assert.True(
            response.IsSuccessStatusCode,
            $"POST по политике вернул {(int)response.StatusCode}: {await response.Content.ReadAsStringAsync()}");

        return upload;
    }

    private async Task ExpireAsync(Guid uploadSessionId)
    {
        await _dbContext.UploadSessions
            .Where(session => session.Id == uploadSessionId)
            .ExecuteUpdateAsync(
                setters => setters.SetProperty(
                    session => session.ExpiresAt,
                    DateTimeOffset.UtcNow.AddMinutes(-1)));

        _dbContext.ChangeTracker.Clear();
    }

    private static byte[] SampleBytes(int sizeBytes)
        => [.. Enumerable.Range(0, sizeBytes).Select(index => (byte)(index % 251))];

    private sealed class FailingDeleteStorage(IObjectStorage inner) : IObjectStorage
    {
        public Task<UploadTarget> CreateUploadTargetAsync(
            string objectKey,
            string contentType,
            long sizeBytes,
            TimeSpan lifetime,
            CancellationToken cancellationToken)
            => inner.CreateUploadTargetAsync(objectKey, contentType, sizeBytes, lifetime, cancellationToken);

        public Task<string> CreateViewUrlAsync(
            string objectKey,
            TimeSpan lifetime,
            CancellationToken cancellationToken)
            => inner.CreateViewUrlAsync(objectKey, lifetime, cancellationToken);

        public Task<StoredObject?> StatAsync(string objectKey, CancellationToken cancellationToken)
            => inner.StatAsync(objectKey, cancellationToken);

        public Task DeleteAsync(string objectKey, CancellationToken cancellationToken)
            => throw new IOException("Хранилище недоступно.");

        public Task<string> ComputeSha256Async(string objectKey, CancellationToken cancellationToken)
            => inner.ComputeSha256Async(objectKey, cancellationToken);
    }
}
