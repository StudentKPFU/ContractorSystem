using System.Text.Json;
using AuditService.Infrastructure.ClickHouse;
using Microsoft.AspNetCore.WebUtilities;

namespace AuditService.Api;

/// <summary>Поиск истории агрегата для администрации города.</summary>
public static class AuditHistoryEndpoints
{
    public static void MapAuditHistory(this WebApplication app)
    {
        app.MapGet("/events", ReadHistoryAsync)
            .RequireAuthorization("CityAdmin")
            .WithName("ReadAuditHistory");
    }

    private static async Task<IResult> ReadHistoryAsync(
        string? aggregateType,
        string? aggregateId,
        int? limit,
        string? cursor,
        ClickHouseAuditHistoryReader reader,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(aggregateType) || aggregateType.Length > 128
            || string.IsNullOrWhiteSpace(aggregateId) || aggregateId.Length > 1024
            || limit is < 1 or > 1000)
        {
            return Results.Problem(statusCode: StatusCodes.Status400BadRequest,
                title: "Invalid aggregateType, aggregateId or limit.");
        }

        AuditHistoryCursor? position = null;
        if (cursor is not null)
        {
            try
            {
                if (cursor.Length > 512)
                {
                    throw new FormatException();
                }

                position = JsonSerializer.Deserialize<AuditHistoryCursor>(WebEncoders.Base64UrlDecode(cursor));
                if (position is null || position.EventId == Guid.Empty || position.OccurredAt == default)
                {
                    throw new FormatException();
                }
            }
            catch (Exception exception) when (exception is FormatException or JsonException or ArgumentException)
            {
                return Results.Problem(statusCode: StatusCodes.Status400BadRequest, title: "Invalid cursor.");
            }
        }

        try
        {
            var page = await reader.ReadAsync(aggregateType, aggregateId, limit ?? 100, position, cancellationToken);
            var events = page.Entries.Select(entry => JsonSerializer.Deserialize<JsonElement>(entry.RawEnvelope)).ToArray();
            var nextCursor = page.NextCursor is null ? null
                : WebEncoders.Base64UrlEncode(JsonSerializer.SerializeToUtf8Bytes(page.NextCursor));
            return Results.Ok(new { events, nextCursor });
        }
        catch (AuditIntegrityException)
        {
            return Results.Problem(statusCode: StatusCodes.Status409Conflict, title: "Audit event integrity conflict.");
        }
        catch (HttpRequestException)
        {
            return Results.Problem(statusCode: StatusCodes.Status503ServiceUnavailable, title: "Audit storage is unavailable.");
        }
    }
}
