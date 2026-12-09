using System.Net;
using System.Net.Http.Json;
using Integration.Tests.Fixtures;
using Integration.Tests.Reports;
using Xunit;

namespace Integration.Tests.Files;

/// <summary>
/// A-01 на уровне HTTP: эндпоинт выдаёт ссылку и отклоняет некорректные запросы.
/// </summary>
[Collection(FileStorageCollection.Name)]
public sealed class UploadsApiTests(PostgresFixture postgres, MinioFixture minio) : IAsyncLifetime
{
    private UploadsApiFactory _factory = default!;
    private HttpClient _client = default!;

    /// <inheritdoc />
    public async Task InitializeAsync()
    {
        var connectionString = await PostgresDatabase.CreateAsync(
            postgres.ConnectionString,
            $"filestorage_api_{Guid.NewGuid():N}",
            CancellationToken.None);

        _factory = new UploadsApiFactory(connectionString, minio.Endpoint);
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

    private static HttpRequestMessage CreateRequest(
        string kind,
        string contentType,
        long sizeBytes,
        bool authenticated)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/uploads")
        {
            Content = JsonContent.Create(new { kind, contentType, sizeBytes }),
        };

        if (authenticated)
        {
            request.Headers.Add(TestAuthHandler.UserHeader, Guid.CreateVersion7().ToString());
        }

        return request;
    }

    private sealed record CreateUploadResponse(
        Guid UploadSessionId,
        string UploadUrl,
        DateTimeOffset ExpiresAt,
        long MaxSizeBytes);
}
