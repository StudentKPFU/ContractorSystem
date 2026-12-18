using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Options;

namespace AuditService.Infrastructure.ClickHouse;

/// <summary>Записывает строки журнала через ClickHouse HTTP-интерфейс.</summary>
public sealed class ClickHouseEventStoreWriter(HttpClient httpClient, IOptions<ClickHouseOptions> options)
{
    private static readonly JsonSerializerOptions SerializerOptions = new(JsonSerializerDefaults.Web);
    private readonly ClickHouseOptions _options = options.Value;

    public Task WriteEventAsync(AuditEventRow row, CancellationToken cancellationToken)
        => InsertAsync("event_store", row, cancellationToken);

    public Task WriteFailureAsync(AuditIngestFailureRow row, CancellationToken cancellationToken)
        => InsertAsync("event_ingest_failure", row, cancellationToken);

    private async Task InsertAsync<T>(string table, T row, CancellationToken cancellationToken)
    {
        var query = $"INSERT INTO `audit`.`{table}` FORMAT JSONEachRow";
        var endpoint = new Uri(
            new Uri(_options.BaseUrl, UriKind.Absolute),
            $"?query={Uri.EscapeDataString(query)}&async_insert=1&wait_for_async_insert=1");

        var serializedRow = JsonSerializer.SerializeToUtf8Bytes(row, SerializerOptions);
        var body = new byte[serializedRow.Length + 1];
        serializedRow.CopyTo(body, 0);
        body[^1] = (byte)'\n';

        using var request = new HttpRequestMessage(HttpMethod.Post, endpoint)
        {
            Content = new ByteArrayContent(body),
        };
        request.Content.Headers.ContentType = new MediaTypeHeaderValue("application/json");
        request.Headers.TryAddWithoutValidation("X-ClickHouse-User", _options.Username);
        request.Headers.TryAddWithoutValidation("X-ClickHouse-Key", _options.Password);

        using var response = await httpClient.SendAsync(request, cancellationToken);
        if (response.IsSuccessStatusCode)
        {
            return;
        }

        var responseBody = await response.Content.ReadAsStringAsync(cancellationToken);
        throw new HttpRequestException(
            $"ClickHouse insert into {table} failed with {(int)response.StatusCode}: {responseBody}",
            inner: null,
            response.StatusCode);
    }
}
