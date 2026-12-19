using Microsoft.AspNetCore.Components;

namespace ContractorSystem.Web.Services;

/// <summary>
/// Навигация, связанная со входом и ролями.
/// </summary>
/// <param name="navigation">Навигация Blazor.</param>
public sealed class AuthService(NavigationManager navigation)
{
    /// <summary>
    /// Адрес входа шлюза с возвратом на указанный путь клиента.
    /// </summary>
    /// <param name="returnUrl">Локальный путь, куда вернуться после входа.</param>
    /// <returns>Адрес <c>/login</c> шлюза.</returns>
    public static string LoginUrl(string returnUrl)
        => $"/login?returnUrl={Uri.EscapeDataString(returnUrl)}";

    /// <summary>
    /// Выход: завершает сессию шлюза и Keycloak.
    /// </summary>
    public void Logout() => navigation.NavigateTo("/logout", forceLoad: true);
}
