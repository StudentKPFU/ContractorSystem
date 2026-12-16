namespace AuditService.Infrastructure.ClickHouse;

/// <summary>Параметры подключения к ClickHouse через HTTP-интерфейс.</summary>
public sealed class ClickHouseOptions
{
    public const string SectionName = "ClickHouse";

    public string BaseUrl { get; set; } = "http://localhost:8123/";

    public string Username { get; set; } = "audit_service";

    public string Password { get; set; } = string.Empty;
}
