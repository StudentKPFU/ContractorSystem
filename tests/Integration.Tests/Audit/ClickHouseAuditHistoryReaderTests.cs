using System.Net;
using System.Text;
using AuditService.Infrastructure.ClickHouse;
using Microsoft.Extensions.Options;
using Xunit;

namespace Integration.Tests.Audit;

public sealed class ClickHouseAuditHistoryReaderTests
{
    [Fact]
    public async Task Read_returns_cursor_after_limit_and_uses_query_parameters()
    {
        const string rows = """
            {"event_id":"e8e1c0c1-03d4-4c62-9ca4-cac3d8f51111","occurred_at":"2026-12-18T12:15:00.000Z","raw_envelope":"{}","content_variants":"1"}
            {"event_id":"e8e1c0c1-03d4-4c62-9ca4-cac3d8f52222","occurred_at":"2026-12-18T12:16:00.000Z","raw_envelope":"{}","content_variants":"1"}
            """;
        var handler = new QueryHandler(rows);
        using var client = new HttpClient(handler);
        var reader = CreateReader(client);

        var page = await reader.ReadAsync("Report", "report/42", 1, null, CancellationToken.None);

        Assert.Single(page.Entries);
        Assert.NotNull(page.NextCursor);
        Assert.Equal(page.Entries[0].EventId, page.NextCursor.EventId);
        Assert.Contains("param_aggregate_type=Report", handler.Uri!.Query);
        Assert.Contains("param_aggregate_id=report%2F42", handler.Uri.Query);
        Assert.Contains("param_row_limit=2", handler.Uri.Query);
        Assert.Contains("GROUP BY event_id", handler.Query);
    }

    [Fact]
    public async Task Read_rejects_conflicting_copies()
    {
        const string row = """
            {"event_id":"e8e1c0c1-03d4-4c62-9ca4-cac3d8f51111","occurred_at":"2026-12-18T12:15:00.000Z","raw_envelope":"{}","content_variants":"2"}
            """;
        using var client = new HttpClient(new QueryHandler(row));
        var reader = CreateReader(client);

        await Assert.ThrowsAsync<AuditIntegrityException>(() =>
            reader.ReadAsync("Report", "report-42", 10, null, CancellationToken.None));
    }

    private static ClickHouseAuditHistoryReader CreateReader(HttpClient client)
        => new(client, Options.Create(new ClickHouseOptions
        {
            BaseUrl = "http://clickhouse:8123/",
            Username = "audit_service",
            Password = "secret",
        }));

    private sealed class QueryHandler(string response) : HttpMessageHandler
    {
        public Uri? Uri { get; private set; }
        public string Query { get; private set; } = string.Empty;

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Uri = request.RequestUri;
            Query = await request.Content!.ReadAsStringAsync(cancellationToken);
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(response, Encoding.UTF8, "application/json"),
            };
        }
    }
}
