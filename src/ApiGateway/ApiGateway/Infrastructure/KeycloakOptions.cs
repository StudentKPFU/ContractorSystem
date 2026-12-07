namespace ApiGateway.Infrastructure;

/// <summary>
/// Параметры клиента Keycloak, от имени которого шлюз проводит вход.
/// </summary>
/// <remarks>
/// <see cref="ClientSecret"/> в репозиторий не попадает: значение приходит из переменной
/// окружения <c>Keycloak__ClientSecret</c> или user-secrets. Клиент конфиденциальный —
/// секрет известен только шлюзу, браузер его не видит.
/// </remarks>
public sealed class KeycloakOptions
{
    /// <summary>Имя секции конфигурации.</summary>
    public const string SectionName = "Keycloak";

    /// <summary>Адрес realm, например <c>http://keycloak:8080/realms/contractor</c>.</summary>
    public required string Authority { get; init; }

    /// <summary>Идентификатор клиента шлюза в Keycloak.</summary>
    public required string ClientId { get; init; }

    /// <summary>Секрет клиента. Хранится вне репозитория.</summary>
    public required string ClientSecret { get; init; }

    /// <summary>
    /// Каталог ключей Data Protection. Должен быть общим для всех реплик шлюза: ключ,
    /// которым зашифрован тикет, обязан быть доступен той реплике, которая читает cookie.
    /// Если не задан, ключи живут в профиле пользователя и теряются при пересоздании контейнера.
    /// </summary>
    public string? DataProtectionPath { get; init; }
}
