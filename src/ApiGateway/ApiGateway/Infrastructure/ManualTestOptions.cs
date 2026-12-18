namespace ApiGateway.Infrastructure;

/// <summary>
/// Параметры локальной консоли ручного теста.
/// </summary>
/// <remarks>
/// Включается только в Development. Для входа используется локальный клиент
/// <c>contractor-cli</c> с direct grant; в production этот путь не используется.
/// </remarks>
public sealed class ManualTestOptions
{
    /// <summary>Имя секции конфигурации.</summary>
    public const string SectionName = "ManualTest";

    /// <summary>Признак включения ручного входа.</summary>
    public bool Enabled { get; init; }

    /// <summary>Клиент Keycloak для получения токена тестового аккаунта.</summary>
    public string ClientId { get; init; } = "contractor-cli";

    /// <summary>Секрет локального клиента.</summary>
    public string ClientSecret { get; init; } = string.Empty;
}
