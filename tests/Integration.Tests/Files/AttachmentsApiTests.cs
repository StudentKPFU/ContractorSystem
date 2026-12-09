using System.Net;
using System.Net.Http.Json;
using FileStorageService.Application.Storage;
using Integration.Tests.Fixtures;
using Integration.Tests.Reports;
using Xunit;

namespace Integration.Tests.Files;

/// <summary>
/// HTTP-сценарии A-03: выдача ссылки на просмотр и проверка прав.
/// </summary>
[Collection(FileStorageCollection.Name)]
public sealed class AttachmentsApiTests(PostgresFixture postgres, MinioFixture minio) : IAsyncLifetime
{
    private FileStorageApiFactory _factory = default!;
    private HttpClient _client = default!;

    /// <inheritdoc />
    public async Task InitializeAsync()
    {
        var connectionString = await PostgresDatabase.CreateAsync(
            postgres.ConnectionString,
            $"filestorage_attachments_{Guid.NewGuid():N}",
            CancellationToken.None);

        _factory = new FileStorageApiFactory(connectionString, minio.Endpoint);
        _client = _factory.CreateClient();
    }

    /// <inheritdoc />
    public async Task DisposeAsync()
    {
        _client.Dispose();
        await _factory.DisposeAsync();
    }

    [Fact]
    public async Task Owner_GetsUrlAndCanDownload()
    {
        var userId = Guid.CreateVersion7();
        var bytes = SampleBytes(1024);
        var attachmentId = await CreateConfirmedAttachmentAsync(userId, bytes, "image/jpeg");

        using var response = await GetUrlAsync(userId, attachmentId);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var body = await response.Content.ReadFromJsonAsync<AttachmentUrlResponse>();

        Assert.NotNull(body);
        Assert.Equal(attachmentId, body.AttachmentId);
        Assert.False(string.IsNullOrWhiteSpace(body.Url));
        Assert.True(body.ExpiresAt > DateTimeOffset.UtcNow);

        using var httpClient = new HttpClient();
        var downloaded = await httpClient.GetByteArrayAsync(body.Url);

        Assert.Equal(bytes, downloaded);
    }

    [Fact]
    public async Task AnotherResident_GetsNotFound()
    {
        var ownerId = Guid.CreateVersion7();
        var bytes = SampleBytes(256);
        var attachmentId = await CreateConfirmedAttachmentAsync(ownerId, bytes, "image/png");

        using var response = await GetUrlAsync(Guid.CreateVersion7(), attachmentId);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Staff_GetsUrl()
    {
        var ownerId = Guid.CreateVersion7();
        var bytes = SampleBytes(256);
        var attachmentId = await CreateConfirmedAttachmentAsync(ownerId, bytes, "image/png");

        using var response = await GetUrlAsync(Guid.CreateVersion7(), attachmentId, roles: "Dispatcher");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task UnknownAttachment_GetsNotFound()
    {
        using var response = await GetUrlAsync(Guid.CreateVersion7(), Guid.CreateVersion7());

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task WithoutAuth_GetsUnauthorized()
    {
        using var response = await _client.GetAsync(
            $"/api/v1/attachments/{Guid.CreateVersion7()}/url");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    private async Task<HttpResponseMessage> GetUrlAsync(Guid userId, Guid attachmentId, string? roles = null)
    {
        var request = new HttpRequestMessage(
            HttpMethod.Get,
            $"/api/v1/attachments/{attachmentId}/url");

        request.Headers.Add(TestAuthHandler.UserHeader, userId.ToString());

        if (roles is not null)
        {
            request.Headers.Add(TestAuthHandler.RolesHeader, roles);
        }

        return await _client.SendAsync(request);
    }

    private async Task<Guid> CreateConfirmedAttachmentAsync(Guid userId, byte[] bytes, string contentType)
    {
        using var createRequest = new HttpRequestMessage(HttpMethod.Post, "/api/v1/uploads")
        {
            Content = JsonContent.Create(new
            {
                kind = "ReportPhoto",
                contentType,
                sizeBytes = bytes.Length,
            }),
        };

        createRequest.Headers.Add(TestAuthHandler.UserHeader, userId.ToString());

        using var createResponse = await _client.SendAsync(createRequest);

        Assert.Equal(HttpStatusCode.Created, createResponse.StatusCode);

        var upload = await createResponse.Content.ReadFromJsonAsync<CreateUploadResponse>();

        Assert.NotNull(upload);

        var target = new UploadTarget(new Uri(upload.Upload.Url), upload.Upload.Fields);
        using var postResponse = await UploadFormClient.PostAsync(target, bytes, contentType);

        Assert.True(
            postResponse.IsSuccessStatusCode,
            $"POST по политике вернул {(int)postResponse.StatusCode}: {await postResponse.Content.ReadAsStringAsync()}");

        var confirmRequest = new HttpRequestMessage(
            HttpMethod.Post,
            $"/api/v1/uploads/{upload.UploadSessionId}/confirm");

        confirmRequest.Headers.Add(TestAuthHandler.UserHeader, userId.ToString());

        using var confirmResponse = await _client.SendAsync(confirmRequest);

        Assert.Equal(HttpStatusCode.OK, confirmResponse.StatusCode);

        var confirmed = await confirmResponse.Content.ReadFromJsonAsync<ConfirmUploadResponse>();

        Assert.NotNull(confirmed);

        return confirmed.AttachmentId;
    }

    private static byte[] SampleBytes(int sizeBytes)
        => [.. Enumerable.Range(0, sizeBytes).Select(index => (byte)(index % 251))];

    private sealed record UploadTargetResponse(string Url, Dictionary<string, string> Fields);

    private sealed record CreateUploadResponse(
        Guid UploadSessionId,
        UploadTargetResponse Upload,
        DateTimeOffset ExpiresAt,
        long MaxSizeBytes);

    private sealed record ConfirmUploadResponse(
        Guid AttachmentId,
        string Status,
        string ContentType,
        long SizeBytes,
        string ChecksumSha256,
        DateTimeOffset UploadedAt);

    private sealed record AttachmentUrlResponse(
        Guid AttachmentId,
        string Url,
        DateTimeOffset ExpiresAt);
}
