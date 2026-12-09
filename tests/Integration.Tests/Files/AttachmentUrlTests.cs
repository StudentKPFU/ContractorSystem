using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using Contracts.Messaging.Outbox;
using FileStorageService.Application.Attachments;
using FileStorageService.Application.Options;
using FileStorageService.Application.Uploads;
using FileStorageService.Infrastructure.Attachments;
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
/// A-03: временная ссылка на просмотр с проверкой прав.
/// </summary>
[Collection(FileStorageCollection.Name)]
public sealed class AttachmentUrlTests(PostgresFixture postgres, MinioFixture minio) : IAsyncLifetime
{
    private static readonly TimeSpan UploadLifetime = TimeSpan.FromMinutes(15);
    private static readonly TimeSpan ViewLifetime = TimeSpan.FromMinutes(5);

    private readonly Guid _ownerId = Guid.CreateVersion7();

    private FileStorageDbContext _dbContext = default!;
    private MinioObjectStorage _objectStorage = default!;
    private CreateUploadHandler _createHandler = default!;
    private ConfirmUploadHandler _confirmHandler = default!;
    private GetAttachmentUrlHandler _urlHandler = default!;
    private MinioOptions _minioOptions = default!;

    /// <inheritdoc />
    public async Task InitializeAsync()
    {
        var connectionString = await PostgresDatabase.CreateAsync(
            postgres.ConnectionString,
            $"filestorage_url_{Guid.NewGuid():N}",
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
            UploadUrlLifetime = UploadLifetime,
            ViewUrlLifetime = ViewLifetime,
        };

        var minioOptions = Options.Create(_minioOptions);
        var fileStorageOptions = Options.Create(new FileStorageOptions());
        var owner = new FakeCurrentUser(_ownerId);

        _objectStorage = new MinioObjectStorage(minioClient, minioOptions);

        _createHandler = new CreateUploadHandler(
            _dbContext,
            _objectStorage,
            owner,
            fileStorageOptions,
            minioOptions,
            NullLogger<CreateUploadHandler>.Instance);

        _confirmHandler = new ConfirmUploadHandler(
            _dbContext,
            _objectStorage,
            owner,
            fileStorageOptions,
            minioOptions,
            new OutboxWriter(_dbContext),
            NullLogger<ConfirmUploadHandler>.Instance);

        _urlHandler = CreateUrlHandler(owner);
    }

    /// <inheritdoc />
    public async Task DisposeAsync() => await _dbContext.DisposeAsync();

    [Fact]
    public async Task Owner_GetsUrlAndCanDownloadBytes()
    {
        var bytes = SampleBytes(1024);
        var attachmentId = await CreateConfirmedAttachmentAsync(bytes, "image/jpeg");

        var result = await _urlHandler.HandleAsync(attachmentId, CancellationToken.None);

        Assert.Equal(attachmentId, result.AttachmentId);
        Assert.False(string.IsNullOrWhiteSpace(result.Url));
        Assert.True(result.ExpiresAt > DateTimeOffset.UtcNow.AddMinutes(4));
        Assert.True(result.ExpiresAt <= DateTimeOffset.UtcNow.AddMinutes(6));

        using var httpClient = new HttpClient();
        var downloaded = await httpClient.GetByteArrayAsync(result.Url);

        Assert.Equal(bytes, downloaded);
    }

    [Fact]
    public async Task AnotherResident_GetsNotFound()
    {
        var bytes = SampleBytes(512);
        var attachmentId = await CreateConfirmedAttachmentAsync(bytes, "image/png");

        var otherUserHandler = CreateUrlHandler(new FakeCurrentUser(Guid.CreateVersion7()));

        await Assert.ThrowsAsync<AttachmentNotFoundException>(
            () => otherUserHandler.HandleAsync(attachmentId, CancellationToken.None));
    }

    [Fact]
    public async Task Staff_CanViewAttachmentOfAnotherUser()
    {
        var bytes = SampleBytes(512);
        var attachmentId = await CreateConfirmedAttachmentAsync(bytes, "image/png");

        var staffHandler = CreateUrlHandler(new FakeCurrentUser(Guid.CreateVersion7())
        {
            Roles = ["Dispatcher"],
        });

        var result = await staffHandler.HandleAsync(attachmentId, CancellationToken.None);

        Assert.Equal(attachmentId, result.AttachmentId);
    }

    [Fact]
    public async Task UnknownAttachment_GetsNotFound()
    {
        await Assert.ThrowsAsync<AttachmentNotFoundException>(
            () => _urlHandler.HandleAsync(Guid.CreateVersion7(), CancellationToken.None));
    }

    [Fact]
    public async Task DeletedAttachment_GetsNotFound()
    {
        var bytes = SampleBytes(256);
        var attachmentId = await CreateConfirmedAttachmentAsync(bytes, "image/jpeg");

        var attachment = await _dbContext.Attachments.SingleAsync(item => item.Id == attachmentId);
        attachment.MarkDeleted();
        await _dbContext.SaveChangesAsync();

        await Assert.ThrowsAsync<AttachmentNotFoundException>(
            () => _urlHandler.HandleAsync(attachmentId, CancellationToken.None));
    }

    [Fact]
    public async Task AnonymousBucketAccess_IsForbidden()
    {
        var bytes = SampleBytes(128);
        var attachmentId = await CreateConfirmedAttachmentAsync(bytes, "image/jpeg");

        var attachment = await _dbContext.Attachments
            .AsNoTracking()
            .SingleAsync(item => item.Id == attachmentId);

        using var httpClient = new HttpClient();
        using var response = await httpClient.GetAsync(
            $"http://{minio.Endpoint}/{MinioFixture.Bucket}/{attachment.ObjectKey}");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    private GetAttachmentUrlHandler CreateUrlHandler(FakeCurrentUser user)
        => new(
            _dbContext,
            _objectStorage,
            user,
            Options.Create(_minioOptions),
            NullLogger<GetAttachmentUrlHandler>.Instance);

    private async Task<Guid> CreateConfirmedAttachmentAsync(byte[] bytes, string contentType)
    {
        var upload = await _createHandler.HandleAsync(
            new CreateUploadCommand("ReportPhoto", contentType, bytes.Length),
            CancellationToken.None);

        using var httpClient = new HttpClient();
        using var content = new ByteArrayContent(bytes);
        content.Headers.ContentType = new MediaTypeHeaderValue(contentType);

        using var response = await httpClient.PutAsync(upload.UploadUrl, content);

        Assert.True(
            response.IsSuccessStatusCode,
            $"PUT по подписанной ссылке вернул {(int)response.StatusCode}: {await response.Content.ReadAsStringAsync()}");

        var confirmed = await _confirmHandler.HandleAsync(upload.UploadSessionId, CancellationToken.None);

        Assert.Equal(ExpectedChecksum(bytes), confirmed.ChecksumSha256);

        return confirmed.AttachmentId;
    }

    private static byte[] SampleBytes(int sizeBytes)
        => [.. Enumerable.Range(0, sizeBytes).Select(index => (byte)(index % 251))];

    private static string ExpectedChecksum(byte[] bytes)
        => Convert.ToHexStringLower(SHA256.HashData(bytes));
}
