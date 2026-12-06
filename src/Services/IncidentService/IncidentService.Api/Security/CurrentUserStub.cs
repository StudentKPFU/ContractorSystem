using IncidentService.Application.Abstractions;

namespace IncidentService.Api.Security;

/// <summary>
/// Заглушка текущего пользователя: читает идентификаторы из заголовков.
/// </summary>
/// <remarks>
/// Временное решение до S-01/S-02: аутентификации ещё нет, поэтому житель и организация
/// берутся из <c>X-User-Id</c> и <c>X-Organization-Id</c>. Заголовки не проверяются и в любом
/// окружении, кроме Development, должны быть заменены реализацией на клеймах Keycloak.
/// STUB-01, STUB-02, STUB-16 — см. <c>docs/assumptions-and-stubs.md</c>.
/// </remarks>
public sealed class CurrentUserStub(IHttpContextAccessor accessor) : ICurrentUser
{
    /// <inheritdoc />
    public Guid? UserId => ReadHeader("X-User-Id");

    /// <inheritdoc />
    public Guid? OrganizationId => ReadHeader("X-Organization-Id");

    private Guid? ReadHeader(string name)
    {
        var value = accessor.HttpContext?.Request.Headers[name].ToString();

        return Guid.TryParse(value, out var parsed) ? parsed : null;
    }
}
