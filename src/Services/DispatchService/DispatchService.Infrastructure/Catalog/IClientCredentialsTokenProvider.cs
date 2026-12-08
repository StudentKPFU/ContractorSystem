namespace DispatchService.Infrastructure.Catalog;

/// <summary>
/// Выдаёт access token сервиса для вызовов внутренних API.
/// </summary>
public interface IClientCredentialsTokenProvider
{
    /// <summary>Возвращает действующий токен, при необходимости обновляя его.</summary>
    /// <param name="cancellationToken">Отмена операции.</param>
    /// <returns>Значение заголовка <c>Authorization</c> вместе со схемой.</returns>
    Task<string> GetAuthorizationHeaderAsync(CancellationToken cancellationToken);
}
