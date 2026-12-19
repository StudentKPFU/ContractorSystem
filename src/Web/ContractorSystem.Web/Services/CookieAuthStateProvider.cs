using System.Net;
using System.Security.Claims;
using Microsoft.AspNetCore.Components.Authorization;

namespace ContractorSystem.Web.Services;

/// <summary>
/// Состояние аутентификации браузера по cookie-сессии шлюза.
/// </summary>
/// <remarks>
/// Токенов в клиенте нет: приложение спрашивает у шлюза <c>/api/auth/me</c>. Ответ 401 означает,
/// что пользователь не вошёл; роли и идентификаторы попадают в <see cref="ClaimsPrincipal"/>,
/// чтобы работали <c>AuthorizeView</c> и <c>[Authorize(Roles = ...)]</c>.
/// </remarks>
/// <param name="api">Клиент API шлюза.</param>
public sealed class CookieAuthStateProvider(ApiClient api) : AuthenticationStateProvider
{
    private CurrentUserInfo? _currentUser;
    private Task<AuthenticationState>? _authenticationState;

    /// <summary>Загруженный пользователь; <c>null</c>, если пользователь не вошёл.</summary>
    public CurrentUserInfo? CurrentUser => _currentUser;

    /// <inheritdoc />
    public override Task<AuthenticationState> GetAuthenticationStateAsync()
        => _authenticationState ??= LoadAsync();

    /// <summary>
    /// Перечитывает пользователя с сервера и уведомляет подписчиков об изменении состояния.
    /// </summary>
    /// <returns>Задача обновления состояния.</returns>
    public async Task RefreshAsync()
    {
        _authenticationState = null;
        _currentUser = null;

        NotifyAuthenticationStateChanged(GetAuthenticationStateAsync());

        await GetAuthenticationStateAsync();
    }

    private async Task<AuthenticationState> LoadAsync()
    {
        try
        {
            _currentUser = await api.GetAsync<CurrentUserInfo>("/api/auth/me");
        }
        catch (ApiException exception) when (exception.StatusCode == HttpStatusCode.Unauthorized)
        {
            _currentUser = null;
        }
        catch (HttpRequestException)
        {
            _currentUser = null;
        }

        if (_currentUser is null)
        {
            return new AuthenticationState(new ClaimsPrincipal(new ClaimsIdentity()));
        }

        var claims = new List<Claim> { new(ClaimTypes.Name, _currentUser.UserName) };
        claims.AddRange(_currentUser.Roles.Select(role => new Claim(ClaimTypes.Role, role)));

        if (_currentUser.EmployeeId is { } employeeId)
        {
            claims.Add(new Claim("employeeId", employeeId.ToString()));
        }

        if (_currentUser.OrganizationId is { } organizationId)
        {
            claims.Add(new Claim("organizationId", organizationId.ToString()));
        }

        if (_currentUser.ResidentId is { } residentId)
        {
            claims.Add(new Claim("residentId", residentId.ToString()));
        }

        var identity = new ClaimsIdentity(claims, "GatewayCookie", ClaimTypes.Name, ClaimTypes.Role);

        return new AuthenticationState(new ClaimsPrincipal(identity));
    }
}
