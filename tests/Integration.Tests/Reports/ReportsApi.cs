using System.Net.Http.Json;
using System.Text.Json;

namespace Integration.Tests.Reports;

/// <summary>
/// Тело запроса регистрации обращения.
/// </summary>
internal sealed record ReportBody(
    string CategoryCode,
    string Description,
    string? AddressText,
    double Latitude,
    double Longitude,
    IReadOnlyList<Guid> AttachmentIds);

/// <summary>
/// Ответ на регистрацию обращения.
/// </summary>
internal sealed record ReportResponse(Guid ReportId, Guid IncidentId, string Status, DateTimeOffset RegisteredAt);

/// <summary>
/// Общие действия тестов Incident API.
/// </summary>
internal static class ReportsApi
{
    /// <summary>Заголовок идемпотентности.</summary>
    public const string IdempotencyKeyHeader = "Idempotency-Key";

    /// <summary>Заголовок жителя для тестовой схемы аутентификации.</summary>
    public const string ResidentHeader = TestAuthHandler.UserHeader;

    /// <summary>Заголовок корреляции.</summary>
    public const string CorrelationHeader = "X-Correlation-Id";

    /// <summary>Корректное тело обращения.</summary>
    public static ReportBody CreateBody(IReadOnlyList<Guid>? attachmentIds = null)
        => new(
            CategoryCode: "WATER",
            Description: "Прорыв трубы во дворе, вода на проезжей части.",
            AddressText: "ул. Ленина, 10",
            Latitude: 55.75,
            Longitude: 37.61,
            AttachmentIds: attachmentIds ?? []);

    /// <summary>Отправляет запрос регистрации обращения.</summary>
    public static Task<HttpResponseMessage> PostAsync(
        HttpClient client,
        Guid? residentId,
        string? idempotencyKey,
        ReportBody body,
        Guid? correlationId = null)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/reports")
        {
            Content = JsonContent.Create(body),
        };

        if (residentId is { } resident)
        {
            request.Headers.Add(ResidentHeader, resident.ToString());
        }

        if (idempotencyKey is not null)
        {
            request.Headers.Add(IdempotencyKeyHeader, idempotencyKey);
        }

        if (correlationId is { } correlation)
        {
            request.Headers.Add(CorrelationHeader, correlation.ToString());
        }

        return client.SendAsync(request);
    }

    /// <summary>Читает тело успешного ответа.</summary>
    public static async Task<ReportResponse> ReadAsync(HttpResponseMessage response)
    {
        var result = await response.Content.ReadFromJsonAsync<ReportResponse>();

        return result ?? throw new InvalidOperationException("Ответ не содержит тела.");
    }

    /// <summary>Проверяет, что ответ — problem+json с расширением correlationId.</summary>
    public static async Task AssertProblemAsync(HttpResponseMessage response, int expectedStatus)
    {
        if ((int)response.StatusCode != expectedStatus)
        {
            throw new InvalidOperationException(
                $"Ожидался статус {expectedStatus}, получен {(int)response.StatusCode}: " +
                await response.Content.ReadAsStringAsync());
        }

        if (response.Content.Headers.ContentType?.MediaType != "application/problem+json")
        {
            throw new InvalidOperationException(
                $"Ожидался problem+json, получен {response.Content.Headers.ContentType?.MediaType}.");
        }

        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());

        if (!document.RootElement.TryGetProperty("correlationId", out _))
        {
            throw new InvalidOperationException("В problem+json нет расширения correlationId.");
        }
    }
}
