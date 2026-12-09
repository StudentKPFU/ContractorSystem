using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Contracts.Events;
using Contracts.Events.Attachment;
using FileStorageService.Api.Middleware;
using FileStorageService.Infrastructure.Persistence;
using Integration.Tests.Fixtures;
using Integration.Tests.Reports;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Integration.Tests.Files;

/// <summary>
/// HTTP-сценарии File Storage: выдача ссылки (A-01) и подтверждение загрузки (A-02).
/// </summary>
[Collection(FileStorageCollection.Name)]
public sealed class UploadsApiTests(PostgresFixture postgres, MinioFixture minio) : IAsyncLifetime
{
    private FileStorageApiFactory _factory = default!;
    private HttpClient _client = default!;

    /// <inheritdoc />
    public async Task InitializeAsync()
    {
        var connectionString = await PostgresDatabase.CreateAsync(
            postgres.ConnectionString,
            $"filestorage_api_{Guid.NewGuid():N}",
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
    public async Task CreateUpload_ReturnsCreatedWithPresignedUrl()
    {
        using var request = CreateRequest("ReportPhoto", "image/jpeg", 1024, authenticated: true);

        using var response = await _client.SendAsync(request);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        var body = await response.Content.ReadFromJsonAsync<CreateUploadResponse>();

        Assert.NotNull(body);
        Assert.NotEqual(Guid.Empty, body.UploadSessionId);
        Assert.False(string.IsNullOrWhiteSpace(body.UploadUrl));
        Assert.Equal(10 * 1024 * 1024, body.MaxSizeBytes);
        Assert.True(body.ExpiresAt > DateTimeOffset.UtcNow);
    }

    [Fact]
    public async Task CreateUpload_WithoutAuth_ReturnsUnauthorized()
    {
        using var request = CreateRequest("ReportPhoto", "image/jpeg", 1024, authenticated: false);

        using var response = await _client.SendAsync(request);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task CreateUpload_WithDisallowedContentType_ReturnsValidationProblem()
    {
        using var request = CreateRequest("ReportPhoto", "text/plain", 1024, authenticated: true);

        using var response = await _client.SendAsync(request);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task ConfirmUpload_AfterPut_ReturnsAvailableAndIsIdempotent()
    {
        var userId = Guid.CreateVersion7();
        var bytes = SampleBytes(1024);
        var upload = await CreateUploadAsync(userId, "ReportPhoto", "image/jpeg", bytes.Length);

        await PutAsync(upload.UploadUrl, bytes, "image/jpeg");

        using var first = await ConfirmAsync(userId, upload.UploadSessionId);

        Assert.Equal(HttpStatusCode.OK, first.StatusCode);

        var body = await first.Content.ReadFromJsonAsync<ConfirmUploadResponse>();

        Assert.NotNull(body);
        Assert.Equal(upload.UploadSessionId, body.AttachmentId);
        Assert.Equal("Available", body.Status);
        Assert.Equal("image/jpeg", body.ContentType);
        Assert.Equal(1024, body.SizeBytes);
        Assert.False(string.IsNullOrWhiteSpace(body.ChecksumSha256));

        using var second = await ConfirmAsync(userId, upload.UploadSessionId);

        Assert.Equal(HttpStatusCode.OK, second.StatusCode);

        var secondBody = await second.Content.ReadFromJsonAsync<ConfirmUploadResponse>();

        Assert.NotNull(secondBody);
        Assert.Equal(body.AttachmentId, secondBody.AttachmentId);
    }

    [Fact]
    public async Task ConfirmUpload_WithoutObject_ReturnsConflict()
    {
        var userId = Guid.CreateVersion7();
        var upload = await CreateUploadAsync(userId, "ReportPhoto", "image/jpeg", 1024);

        using var response = await ConfirmAsync(userId, upload.UploadSessionId);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task ConfirmUpload_CorrelationIdFlowsToEventAndResponse()
    {
        var userId = Guid.CreateVersion7();
        var correlationId = Guid.CreateVersion7();
        var bytes = SampleBytes(256);
        var upload = await CreateUploadAsync(userId, "ReportPhoto", "image/jpeg", bytes.Length);

        await PutAsync(upload.UploadUrl, bytes, "image/jpeg");

        var request = new HttpRequestMessage(
            HttpMethod.Post,
            $"/api/v1/uploads/{upload.UploadSessionId}/confirm");

        request.Headers.Add(TestAuthHandler.UserHeader, userId.ToString());
        request.Headers.Add(CorrelationMiddleware.HeaderName, correlationId.ToString());

        using var response = await _client.SendAsync(request);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(
            correlationId.ToString(),
            response.Headers.GetValues(CorrelationMiddleware.HeaderName).Single());

        await using var scope = _factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<FileStorageDbContext>();
        var outbox = await dbContext.Outbox.AsNoTracking().SingleAsync();

        var envelope = EventSerializer.Deserialize<EventEnvelope<AttachmentUploadedV1>>(outbox.Payload);

        Assert.Equal(correlationId, envelope.CorrelationId);
    }

    private async Task<CreateUploadResponse> CreateUploadAsync(
        Guid userId,
        string kind,
        string contentType,
        long sizeBytes)
    {
        using var request = CreateRequest(kind, contentType, sizeBytes, authenticated: true, userId);

        using var response = await _client.SendAsync(request);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        var body = await response.Content.ReadFromJsonAsync<CreateUploadResponse>();

        Assert.NotNull(body);

        return body;
    }

    private async Task<HttpResponseMessage> ConfirmAsync(Guid userId, Guid uploadSessionId)
    {
        var request = new HttpRequestMessage(
            HttpMethod.Post,
            $"/api/v1/uploads/{uploadSessionId}/confirm");

        request.Headers.Add(TestAuthHandler.UserHeader, userId.ToString());

        return await _client.SendAsync(request);
    }

    private static async Task PutAsync(string url, byte[] bytes, string contentType)
    {
        // Подписанный URL ведёт в MinIO, а не в тестовый сервер: клиент WebApplicationFactory
        // перехватывает все запросы, поэтому для прямой загрузки нужен обычный HttpClient.
        using var httpClient = new HttpClient();
        using var content = new ByteArrayContent(bytes);
        content.Headers.ContentType = new MediaTypeHeaderValue(contentType);

        using var response = await httpClient.PutAsync(url, content);

        Assert.True(
            response.IsSuccessStatusCode,
            $"PUT по подписанной ссылке вернул {(int)response.StatusCode}: {await response.Content.ReadAsStringAsync()}");
    }

    private static HttpRequestMessage CreateRequest(
        string kind,
        string contentType,
        long sizeBytes,
        bool authenticated,
        Guid? userId = null)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/uploads")
        {
            Content = JsonContent.Create(new { kind, contentType, sizeBytes }),
        };

        if (authenticated)
        {
            request.Headers.Add(
                TestAuthHandler.UserHeader,
                (userId ?? Guid.CreateVersion7()).ToString());
        }

        return request;
    }

    private static byte[] SampleBytes(int sizeBytes)
        => [.. Enumerable.Range(0, sizeBytes).Select(index => (byte)(index % 251))];

    private sealed record CreateUploadResponse(
        Guid UploadSessionId,
        string UploadUrl,
        DateTimeOffset ExpiresAt,
        long MaxSizeBytes);

    private sealed record ConfirmUploadResponse(
        Guid AttachmentId,
        string Status,
        string ContentType,
        long SizeBytes,
        string ChecksumSha256,
        DateTimeOffset UploadedAt);
}
