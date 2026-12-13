using System.Security.Cryptography;
using Contracts.Events;
using Contracts.Events.Attachment;
using Contracts.Messaging.Outbox;
using FileStorageService.Application.Options;
using FileStorageService.Application.Uploads;
using FileStorageService.Domain.Attachments;
using FileStorageService.Domain.Uploads;
using FileStorageService.Infrastructure.Persistence;
using FileStorageService.Infrastructure.Storage;
using FileStorageService.Infrastructure.Uploads;
using Integration.Tests.Fixtures;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Minio;
using Minio.DataModel.Args;
using Xunit;

namespace Integration.Tests.Files;

/// <summary>
/// A-02: подтверждение загрузки, проверка объекта, вложение и событие <c>AttachmentUploaded</c>.
/// </summary>
[Collection(FileStorageCollection.Name)]
public sealed class ConfirmUploadTests(PostgresFixture postgres, MinioFixture minio) : IAsyncLifetime
{
    private static readonly TimeSpan UploadLifetime = TimeSpan.FromMinutes(15);

    private readonly Guid _ownerId = Guid.CreateVersion7();

    private FileStorageDbContext _dbContext = default!;
    private MinioObjectStorage _objectStorage = default!;
    private IMinioClient _minioClient = default!;
    private CreateUploadHandler _createHandler = default!;
    private ConfirmUploadHandler _confirmHandler = default!;
    private MinioOptions _minioOptions = default!;

    /// <inheritdoc />
    public async Task InitializeAsync()
    {
        var connectionString = await PostgresDatabase.CreateAsync(
            postgres.ConnectionString,
            $"filestorage_confirm_{Guid.NewGuid():N}",
            CancellationToken.None);

        _dbContext = new FileStorageDbContext(
            new DbContextOptionsBuilder<FileStorageDbContext>()
                .UseNpgsql(connectionString)
                .Options);

        await _dbContext.Database.MigrateAsync();

        _minioClient = new MinioClient()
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

        var minioOptions = Options.Create(_minioOptions);
        var fileStorageOptions = Options.Create(new FileStorageOptions());
        var user = new FakeCurrentUser(_ownerId);

        _objectStorage = new MinioObjectStorage(_minioClient, minioOptions);

        _createHandler = new CreateUploadHandler(
            _dbContext,
            _objectStorage,
            user,
            fileStorageOptions,
            minioOptions,
            NullLogger<CreateUploadHandler>.Instance);

        _confirmHandler = new ConfirmUploadHandler(
            _dbContext,
            _objectStorage,
            user,
            fileStorageOptions,
            minioOptions,
            new OutboxWriter(_dbContext),
            NullLogger<ConfirmUploadHandler>.Instance);
    }

    /// <inheritdoc />
    public async Task DisposeAsync() => await _dbContext.DisposeAsync();

    [Fact]
    public async Task ConfirmUpload_CreatesAvailableAttachmentAndEvent()
    {
        var bytes = SampleBytes(1024);
        var upload = await CreateUploadAsync(bytes.Length, "image/jpeg");

        await PostFormAsync(upload.Upload, bytes, "image/jpeg");

        var result = await _confirmHandler.HandleAsync(upload.UploadSessionId, CancellationToken.None);

        Assert.Equal(upload.UploadSessionId, result.AttachmentId);
        Assert.Equal("Available", result.Status);
        Assert.Equal("image/jpeg", result.ContentType);
        Assert.Equal(1024, result.SizeBytes);
        Assert.Equal(ExpectedChecksum(bytes), result.ChecksumSha256);
        Assert.True(result.UploadedAt > DateTimeOffset.UtcNow.AddMinutes(-1));

        var attachment = await _dbContext.Attachments
            .AsNoTracking()
            .SingleAsync(item => item.Id == upload.UploadSessionId);

        Assert.Equal(AttachmentStatus.Available, attachment.Status);
        Assert.Equal(_ownerId, attachment.OwnerId);
        Assert.Equal(MinioFixture.Bucket, attachment.Bucket);
        Assert.Equal(result.ChecksumSha256, attachment.ChecksumSha256);

        var session = await _dbContext.UploadSessions
            .AsNoTracking()
            .SingleAsync(item => item.Id == upload.UploadSessionId);

        Assert.Equal(UploadSessionStatus.Uploaded, session.Status);
        Assert.NotNull(session.CompletedAt);

        var outbox = await _dbContext.Outbox.AsNoTracking().SingleAsync();

        Assert.Equal(EventTypeNames.AttachmentUploaded, outbox.EventType);
        Assert.Equal(AggregateTypes.Attachment, outbox.AggregateType);
        Assert.Equal(upload.UploadSessionId.ToString(), outbox.AggregateId);
        Assert.DoesNotContain("objectKey", outbox.Payload, StringComparison.Ordinal);

        var envelope = EventSerializer.Deserialize<EventEnvelope<AttachmentUploadedV1>>(outbox.Payload);

        Assert.Equal(upload.UploadSessionId, envelope.Payload.AttachmentId);
        Assert.Equal(_ownerId, envelope.Payload.OwnerId);
        Assert.Null(envelope.Payload.TenantId);
        Assert.Equal("image/jpeg", envelope.Payload.ContentType);
        Assert.Equal(1024, envelope.Payload.SizeBytes);
        Assert.Equal(result.UploadedAt, envelope.Payload.UploadedAt);
        Assert.Equal(_ownerId, envelope.ActorId);
    }

    [Fact]
    public async Task ConfirmUpload_Twice_IsIdempotent()
    {
        var bytes = SampleBytes(512);
        var upload = await CreateUploadAsync(bytes.Length, "image/png");
        await PostFormAsync(upload.Upload, bytes, "image/png");

        var first = await _confirmHandler.HandleAsync(upload.UploadSessionId, CancellationToken.None);
        var second = await _confirmHandler.HandleAsync(upload.UploadSessionId, CancellationToken.None);

        Assert.Equal(first, second);
        Assert.Equal(1, await _dbContext.Attachments.CountAsync());
        Assert.Equal(1, await _dbContext.Outbox.CountAsync());
    }

    [Fact]
    public async Task ConfirmUpload_WithoutUploadedObject_ThrowsNotCompleted()
    {
        var upload = await CreateUploadAsync(1024, "image/jpeg");

        await Assert.ThrowsAsync<UploadNotCompletedException>(
            () => _confirmHandler.HandleAsync(upload.UploadSessionId, CancellationToken.None));

        Assert.Equal(0, await _dbContext.Attachments.CountAsync());

        var session = await _dbContext.UploadSessions
            .AsNoTracking()
            .SingleAsync(item => item.Id == upload.UploadSessionId);

        Assert.Equal(UploadSessionStatus.Issued, session.Status);
    }

    [Fact]
    public async Task ConfirmUpload_WithSizeMismatch_DeletesObjectAndThrows()
    {
        var bytes = SampleBytes(1024);
        var upload = await CreateUploadAsync(2048, "image/jpeg");

        var session = await _dbContext.UploadSessions
            .AsNoTracking()
            .SingleAsync(item => item.Id == upload.UploadSessionId);

        // Обходим политику напрямую через хранилище: проверяем вторую линию защиты confirm.
        await PutDirectAsync(session.ObjectKey, bytes, "image/jpeg");

        await Assert.ThrowsAsync<UploadMismatchException>(
            () => _confirmHandler.HandleAsync(upload.UploadSessionId, CancellationToken.None));

        var storedSession = await _dbContext.UploadSessions
            .AsNoTracking()
            .SingleAsync(item => item.Id == upload.UploadSessionId);

        Assert.Null(await _objectStorage.StatAsync(storedSession.ObjectKey, CancellationToken.None));
        Assert.Equal(0, await _dbContext.Attachments.CountAsync());
    }

    [Fact]
    public async Task ConfirmUpload_WithContentTypeMismatch_DeletesObjectAndThrows()
    {
        var bytes = SampleBytes(1024);
        var upload = await CreateUploadAsync(bytes.Length, "image/png");

        var session = await _dbContext.UploadSessions
            .AsNoTracking()
            .SingleAsync(item => item.Id == upload.UploadSessionId);

        // Прямая запись в обход политики: confirm должен отклонить неверный MIME-тип.
        await PutDirectAsync(session.ObjectKey, bytes, "text/plain");

        await Assert.ThrowsAsync<UploadMismatchException>(
            () => _confirmHandler.HandleAsync(upload.UploadSessionId, CancellationToken.None));

        var storedSession = await _dbContext.UploadSessions
            .AsNoTracking()
            .SingleAsync(item => item.Id == upload.UploadSessionId);

        Assert.Null(await _objectStorage.StatAsync(storedSession.ObjectKey, CancellationToken.None));
        Assert.Equal(0, await _dbContext.Attachments.CountAsync());
    }

    [Fact]
    public async Task ConfirmUpload_AfterExpiry_MarksExpiredAndThrows()
    {
        var upload = await CreateUploadWithLifetimeAsync(
            1024,
            "image/jpeg",
            TimeSpan.FromMilliseconds(50));

        await Task.Delay(TimeSpan.FromMilliseconds(150));

        await Assert.ThrowsAsync<UploadSessionExpiredException>(
            () => _confirmHandler.HandleAsync(upload.UploadSessionId, CancellationToken.None));

        var session = await _dbContext.UploadSessions
            .AsNoTracking()
            .SingleAsync(item => item.Id == upload.UploadSessionId);

        Assert.Equal(UploadSessionStatus.Expired, session.Status);
    }

    [Fact]
    public async Task ConfirmUpload_ByAnotherUser_ThrowsNotFound()
    {
        var upload = await CreateUploadAsync(1024, "image/jpeg");

        var otherUserHandler = new ConfirmUploadHandler(
            _dbContext,
            _objectStorage,
            new FakeCurrentUser(Guid.CreateVersion7()),
            Options.Create(new FileStorageOptions()),
            Options.Create(_minioOptions),
            new OutboxWriter(_dbContext),
            NullLogger<ConfirmUploadHandler>.Instance);

        await Assert.ThrowsAsync<UploadSessionNotFoundException>(
            () => otherUserHandler.HandleAsync(upload.UploadSessionId, CancellationToken.None));
    }

    private async Task<CreateUploadResult> CreateUploadAsync(long sizeBytes, string contentType)
        => await _createHandler.HandleAsync(
            new CreateUploadCommand("ReportPhoto", contentType, sizeBytes),
            CancellationToken.None);

    private async Task<CreateUploadResult> CreateUploadWithLifetimeAsync(
        long sizeBytes,
        string contentType,
        TimeSpan lifetime)
    {
        var options = Options.Create(new MinioOptions
        {
            Endpoint = _minioOptions.Endpoint,
            AccessKey = _minioOptions.AccessKey,
            SecretKey = _minioOptions.SecretKey,
            Bucket = _minioOptions.Bucket,
            UploadPolicyLifetime = lifetime,
            ViewUrlLifetime = _minioOptions.ViewUrlLifetime,
        });

        var handler = new CreateUploadHandler(
            _dbContext,
            _objectStorage,
            new FakeCurrentUser(_ownerId),
            Options.Create(new FileStorageOptions()),
            options,
            NullLogger<CreateUploadHandler>.Instance);

        return await handler.HandleAsync(
            new CreateUploadCommand("ReportPhoto", contentType, sizeBytes),
            CancellationToken.None);
    }

    private static async Task PostFormAsync(
        FileStorageService.Application.Storage.UploadTarget target,
        byte[] bytes,
        string contentType)
    {
        using var response = await UploadFormClient.PostAsync(target, bytes, contentType);

        Assert.True(
            response.IsSuccessStatusCode,
            $"POST по политике вернул {(int)response.StatusCode}: {await response.Content.ReadAsStringAsync()}");
    }

    private async Task PutDirectAsync(string objectKey, byte[] bytes, string contentType)
    {
        using var stream = new MemoryStream(bytes);

        await _minioClient.PutObjectAsync(new PutObjectArgs()
            .WithBucket(MinioFixture.Bucket)
            .WithObject(objectKey)
            .WithStreamData(stream)
            .WithObjectSize(bytes.Length)
            .WithContentType(contentType));
    }

    private static byte[] SampleBytes(int sizeBytes)
        => [.. Enumerable.Range(0, sizeBytes).Select(index => (byte)(index % 251))];

    private static string ExpectedChecksum(byte[] bytes)
        => Convert.ToHexStringLower(SHA256.HashData(bytes));
}
