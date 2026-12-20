using System.Security.Claims;
using System.Text.Json.Serialization;

namespace NotifyService.Application.Notifications;

/// <summary>Сигнал клиенту о том, что связанные данные изменились.</summary>
/// <param name="Type">Тип события-источника из каталога событий.</param>
/// <param name="EntityId">Идентификатор основного агрегата события.</param>
/// <param name="RelatedId">Дополнительный идентификатор (например, инцидент или разбор).</param>
public sealed record NotificationSignal(
    [property: JsonPropertyName("type")] string Type,
    [property: JsonPropertyName("entityId")] Guid? EntityId = null,
    [property: JsonPropertyName("relatedId")] Guid? RelatedId = null);

/// <summary>Отправляет сигнал об изменении данных в группы SignalR.</summary>
public interface INotificationSignalPublisher
{
    /// <summary>Отправляет сигнал указанным группам.</summary>
    /// <param name="groups">Имена групп получателей.</param>
    /// <param name="signal">Сигнал для клиентов.</param>
    /// <param name="cancellationToken">Отмена операции.</param>
    Task PublishAsync(
        IReadOnlyCollection<string> groups,
        NotificationSignal signal,
        CancellationToken cancellationToken = default);
}

/// <summary>Имена групп SignalR для адресации сигналов.</summary>
public static class RecipientGroups
{
    /// <summary>Группа конкретного пользователя.</summary>
    /// <param name="userId">Идентификатор сотрудника или жителя.</param>
    /// <returns>Имя группы.</returns>
    public static string User(Guid userId) => $"user:{userId}";

    /// <summary>Группа всех соединений с указанной ролью.</summary>
    /// <param name="role">Роль Keycloak.</param>
    /// <returns>Имя группы.</returns>
    public static string Role(string role) => $"role:{role}";

    /// <summary>Группа диспетчеров организации.</summary>
    /// <param name="organizationId">Идентификатор организации.</param>
    /// <returns>Имя группы.</returns>
    public static string OrganizationDispatchers(Guid organizationId) => $"org:{organizationId}:dispatcher";

    /// <summary>Группа исполнителей и бригадиров организации.</summary>
    /// <param name="organizationId">Идентификатор организации.</param>
    /// <returns>Имя группы.</returns>
    public static string OrganizationWorkers(Guid organizationId) => $"org:{organizationId}:worker";

    /// <summary>Возвращает группы соединения по claims пользователя.</summary>
    /// <param name="user">Аутентифицированный пользователь.</param>
    /// <returns>Группы, в которые нужно добавить соединение.</returns>
    public static IReadOnlyList<string> ForUser(ClaimsPrincipal user)
    {
        ArgumentNullException.ThrowIfNull(user);

        var groups = new HashSet<string>(StringComparer.Ordinal);
        var employeeId = user.FindFirst("employeeId")?.Value;
        var residentId = user.FindFirst("residentId")?.Value;
        var subject = user.FindFirst("sub")?.Value;
        var userId = employeeId ?? residentId ?? subject;

        if (Guid.TryParse(userId, out var parsedUserId))
        {
            groups.Add(User(parsedUserId));
        }

        var roles = user.FindAll("roles")
            .Concat(user.FindAll(ClaimTypes.Role))
            .Select(claim => claim.Value)
            .Where(role => !string.IsNullOrWhiteSpace(role))
            .Distinct(StringComparer.Ordinal)
            .ToArray();

        foreach (var role in roles)
        {
            groups.Add(Role(role));
        }

        var organizationClaim = user.FindFirst("organizationId")?.Value;
        if (Guid.TryParse(organizationClaim, out var organizationId))
        {
            if (roles.Contains("Dispatcher", StringComparer.OrdinalIgnoreCase))
            {
                groups.Add(OrganizationDispatchers(organizationId));
            }

            if (roles.Contains("Worker", StringComparer.OrdinalIgnoreCase)
                || roles.Contains("Foreman", StringComparer.OrdinalIgnoreCase))
            {
                groups.Add(OrganizationWorkers(organizationId));
            }
        }

        return [.. groups];
    }
}
