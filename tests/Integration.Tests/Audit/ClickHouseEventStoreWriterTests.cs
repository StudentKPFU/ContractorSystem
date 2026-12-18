using System.Net;
using System.Text;
using AuditService.Infrastructure.ClickHouse;
using Microsoft.Extensions.Options;
using Xunit;

namespace Integration.Tests.Audit;

public sealed class ClickHouseEventStoreWriterTests
{
    [Fact]
    public async Task WriteEvent_sends_json_each_row_and_waits_for_async_insert()
    {
        var handler = new CaptureHandler();
        using var httpClient = new HttpClient(handler);
        var options = Options.Create(new ClickHouseOptions
        {
            BaseUrl = "http://clickhouse:8123/",
            Username = "audit_service",
            Password = "secret",
        });
        var writer = new ClickHouseEventStoreWriter(httpClient, options);
        var row = new AuditEventRow(
            Guid.Parse("e8e1c0c1-03d4-4c62-9ca4-cac3d8f51111"),
            "incident.events",
            1,
            9,
            "Report",
            "report-42",
            "ReportCreated",
            1,
            DateTimeOffset.Parse("2026-12-18T12:15:00Z"),
            Guid.Parse("e8e1c0c1-03d4-4c62-9ca4-cac3d8f52222"),
            null,
            null,
            null,
            null,
            "{\"eventType\":\"ReportCreated\"}",
            new string('a', 64));

        await writer.WriteEventAsync(row, CancellationToken.None);

        Assert.NotNull(handler.RequestUri);
        Assert.Contains("INSERT%20INTO%20%60audit%60.%60event_store%60%20FORMAT%20JSONEachRow", handler.RequestUri.Query);
        Assert.Contains("async_insert=1", handler.RequestUri.Query);
        Assert.Contains("wait_for_async_insert=1", handler.RequestUri.Query);
        Assert.Equal("audit_service", handler.User);
        Assert.Equal("secret", handler.Password);
        Assert.Contains("\"aggregate_type\":\"Report\"", handler.Body);
        Assert.Contains("\"raw_sha256\":\"" + new string('a', 64) + "\"", handler.Body);
        Assert.EndsWith("\n", handler.Body);
    }

    [Fact]
    public async Task WriteFailure_throws_when_clickhouse_rejects_insert()
    {
        var handler = new CaptureHandler(HttpStatusCode.BadRequest, "invalid column");
        using var httpClient = new HttpClient(handler);
        var writer = new ClickHouseEventStoreWriter(
            httpClient,
            Options.Create(new ClickHouseOptions
            {
                BaseUrl = "http://clickhouse:8123/",
                Username = "audit_service",
                Password = "secret",
            }));

        var exception = await Assert.ThrowsAsync<HttpRequestException>(() => writer.WriteFailureAsync(
            new AuditIngestFailureRow("incident.events", 0, 3, "bm90LWpzb24=", "invalid json"),
            CancellationToken.None));

        Assert.Contains("invalid column", exception.Message);
    }

    private sealed class CaptureHandler(HttpStatusCode statusCode = HttpStatusCode.OK, string responseBody = "") : HttpMessageHandler
    {
        public Uri? RequestUri { get; private set; }
        public string? User { get; private set; }
        public string? Password { get; private set; }
        public string Body { get; private set; } = string.Empty;

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            RequestUri = request.RequestUri;
            User = request.Headers.GetValues("X-ClickHouse-User").Single();
            Password = request.Headers.GetValues("X-ClickHouse-Key").Single();
            Body = await request.Content!.ReadAsStringAsync(cancellationToken);

            return new HttpResponseMessage(statusCode)
            {
                Content = new StringContent(responseBody, Encoding.UTF8),
            };
        }
    }
}
