using System.Globalization;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Options;

namespace AuditService.Infrastructure.ClickHouse;

/// <summary>Позиция следующей страницы в истории агрегата.</summary>
public sealed record AuditHistoryCursor(DateTimeOffset OccurredAt, Guid EventId);

/// <summary>Логическая запись журнала без повторных доставок Kafka.</summary>
public sealed record AuditHistoryEntry(Guid EventId, DateTimeOffset OccurredAt, string RawEnvelope);

public sealed record AuditHistoryPage(IReadOnlyList<AuditHistoryEntry> Entries, AuditHistoryCursor? NextCursor);

/// <summary>Один eventId встретился с разным содержимым.</summary>
public sealed class AuditIntegrityException(Guid eventId)
    : Exception($"Conflicting payloads for audit event {eventId}.")
{
}

/// <summary>Читает историю агрегата, сворачивая повторы по event_id.</summary>
public sealed class ClickHouseAuditHistoryReader(HttpClient httpClient, IOptions<ClickHouseOptions> options)
{
    private readonly ClickHouseOptions _options = options.Value;

    // Старые версии Audit записывали события счёта как Penalty, а отклонение обращения как Incident.
    private const string Query = """
        SELECT event_id, occurred_at, raw_envelope, content_variants
        FROM
        (
            SELECT event_id,
                   argMin(occurred_at, tuple(ingested_at, topic, kafka_partition, kafka_offset)) AS occurred_at,
                   argMin(raw_envelope, tuple(ingested_at, topic, kafka_partition, kafka_offset)) AS raw_envelope,
                   uniqExact(tuple(raw_sha256,
                       multiIf(aggregate_type = 'Penalty' AND event_type IN ('InvoiceIssued', 'InvoicePaymentRegistered'), 'Invoice',
                               aggregate_type = 'Incident' AND event_type = 'IncidentRejected', 'Report', aggregate_type),
                       aggregate_id)) AS content_variants
            FROM audit.event_store
            WHERE event_id IN
            (
                SELECT event_id FROM audit.event_store
                WHERE aggregate_id = {aggregate_id:String}
                  AND (aggregate_type = {aggregate_type:String}
                       OR ({aggregate_type:String} = 'Invoice' AND aggregate_type = 'Penalty'
                           AND event_type IN ('InvoiceIssued', 'InvoicePaymentRegistered'))
                       OR ({aggregate_type:String} = 'Report' AND aggregate_type = 'Incident'
                           AND event_type = 'IncidentRejected'))
                  AND NOT ({aggregate_type:String} = 'Penalty' AND aggregate_type = 'Penalty'
                           AND event_type IN ('InvoiceIssued', 'InvoicePaymentRegistered'))
                  AND NOT ({aggregate_type:String} = 'Incident' AND aggregate_type = 'Incident'
                           AND event_type = 'IncidentRejected')
            )
            GROUP BY event_id
        )
        WHERE {has_cursor:UInt8} = 0
           OR (occurred_at, event_id) > (toDateTime64({cursor_time:String}, 3, 'UTC'), {cursor_id:UUID})
        ORDER BY occurred_at, event_id
        LIMIT {row_limit:UInt32}
        FORMAT JSONEachRow
        """;

    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        NumberHandling = JsonNumberHandling.AllowReadingFromString,
    };

    public async Task<AuditHistoryPage> ReadAsync(
        string aggregateType,
        string aggregateId,
        int limit,
        AuditHistoryCursor? cursor,
        CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(aggregateType);
        ArgumentException.ThrowIfNullOrWhiteSpace(aggregateId);
        ArgumentOutOfRangeException.ThrowIfLessThan(limit, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(limit, 1000);

        var cursorTime = (cursor?.OccurredAt ?? DateTimeOffset.UnixEpoch).UtcDateTime
            .ToString("yyyy-MM-dd HH:mm:ss.fff", CultureInfo.InvariantCulture);
        var parameters = string.Join('&',
            "date_time_output_format=iso",
            $"param_aggregate_type={Uri.EscapeDataString(aggregateType)}",
            $"param_aggregate_id={Uri.EscapeDataString(aggregateId)}",
            $"param_has_cursor={(cursor is null ? 0 : 1)}",
            $"param_cursor_time={Uri.EscapeDataString(cursorTime)}",
            $"param_cursor_id={cursor?.EventId ?? Guid.Empty}",
            $"param_row_limit={limit + 1}");
        var endpoint = new Uri(new Uri(_options.BaseUrl, UriKind.Absolute), $"?{parameters}");

        using var request = new HttpRequestMessage(HttpMethod.Post, endpoint)
        {
            Content = new StringContent(Query, Encoding.UTF8, "text/plain"),
        };
        request.Headers.TryAddWithoutValidation("X-ClickHouse-User", _options.Username);
        request.Headers.TryAddWithoutValidation("X-ClickHouse-Key", _options.Password);
        using var response = await httpClient.SendAsync(request, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            var error = await response.Content.ReadAsStringAsync(cancellationToken);
            throw new HttpRequestException($"ClickHouse history query failed: {error}", null, response.StatusCode);
        }

        var body = await response.Content.ReadAsStringAsync(cancellationToken);
        var entries = new List<AuditHistoryEntry>();
        foreach (var line in body.Split('\n', StringSplitOptions.RemoveEmptyEntries))
        {
            var row = JsonSerializer.Deserialize<HistoryRow>(line, SerializerOptions)
                ?? throw new InvalidDataException("ClickHouse returned an empty history row.");
            if (row.ContentVariants > 1)
            {
                throw new AuditIntegrityException(row.EventId);
            }

            entries.Add(new AuditHistoryEntry(row.EventId, row.OccurredAt, row.RawEnvelope));
        }

        var hasNext = entries.Count > limit;
        if (hasNext)
        {
            entries.RemoveAt(entries.Count - 1);
        }

        var last = entries.LastOrDefault();
        return new AuditHistoryPage(entries, hasNext && last is not null
            ? new AuditHistoryCursor(last.OccurredAt, last.EventId)
            : null);
    }

    private sealed record HistoryRow(
        [property: JsonPropertyName("event_id")] Guid EventId,
        [property: JsonPropertyName("occurred_at")] DateTimeOffset OccurredAt,
        [property: JsonPropertyName("raw_envelope")] string RawEnvelope,
        [property: JsonPropertyName("content_variants")] ulong ContentVariants);
}
