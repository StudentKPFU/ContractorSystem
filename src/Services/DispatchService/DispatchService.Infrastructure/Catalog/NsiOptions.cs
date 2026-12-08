namespace DispatchService.Infrastructure.Catalog;

/// <summary>
/// Настройки связи с NSI.
/// </summary>
public sealed class NsiOptions
{
    /// <summary>Имя секции конфигурации.</summary>
    public const string SectionName = "Nsi";

    /// <summary>Адрес gRPC-сервиса NSI (HTTP/2).</summary>
    public string GrpcAddress { get; set; } = "http://localhost:5236";

    /// <summary>Период сверки версий справочников, когда событий нет.</summary>
    public TimeSpan ReconcileInterval { get; set; } = TimeSpan.FromMinutes(5);

    /// <summary>Сколько объектов запрашивать в одной партии снимка.</summary>
    public int BatchSize { get; set; } = 500;

    /// <summary>Таймаут одного вызова gRPC.</summary>
    public TimeSpan RequestTimeout { get; set; } = TimeSpan.FromSeconds(30);

    /// <summary>Синхронизировать проекции при старте и по таймеру.</summary>
    public bool Enabled { get; set; } = true;
}

/// <summary>
/// Настройки получения сервисного токена Keycloak (client credentials).
/// </summary>
public sealed class ServiceTokenOptions
{
    /// <summary>Имя секции конфигурации.</summary>
    public const string SectionName = "ServiceToken";

    /// <summary>Адрес token endpoint реалма.</summary>
    public string TokenEndpoint { get; set; } = "http://localhost:8080/realms/contractor/protocol/openid-connect/token";

    /// <summary>Идентификатор клиента-сервиса.</summary>
    public string ClientId { get; set; } = "contractor-services";

    /// <summary>Секрет клиента-сервиса.</summary>
    public string ClientSecret { get; set; } = string.Empty;
}
