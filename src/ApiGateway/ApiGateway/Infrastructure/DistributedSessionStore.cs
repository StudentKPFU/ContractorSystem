using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Caching.Distributed;

namespace ApiGateway.Infrastructure;

/// <summary>
/// Хранит тикет аутентификации в распределённом кэше.
/// </summary>
/// <remarks>
/// По умолчанию cookie-аутентификация держит тикет в памяти процесса: несколько реплик
/// шлюза не увидят сессию друг друга, а перезапуск разлогинит всех. Здесь тикет лежит в
/// Redis, cookie содержит только ключ, а сам тикет зашифрован Data Protection.
/// Токены (<c>access_token</c>, <c>refresh_token</c>) остаются внутри тикета и в браузер
/// не попадают никогда.
/// </remarks>
public sealed class DistributedSessionStore(
    IDistributedCache cache,
    IDataProtectionProvider dataProtection,
    TicketStoreOptions options) : ITicketStore
{
    private const string ProtectorPurpose = "ApiGateway.AuthTicket";

    private readonly IDataProtector _protector = dataProtection.CreateProtector(ProtectorPurpose);

    /// <inheritdoc />
    public async Task<string> StoreAsync(AuthenticationTicket ticket)
    {
        var key = Guid.CreateVersion7().ToString();
        await RenewAsync(key, ticket);
        return key;
    }

    /// <inheritdoc />
    public async Task RenewAsync(string key, AuthenticationTicket ticket)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);

        var serialized = TicketSerializer.Default.Serialize(ticket);
        var protectedData = _protector.Protect(serialized);

        await cache.SetAsync(
            BuildCacheKey(key),
            protectedData,
            new DistributedCacheEntryOptions
            {
                AbsoluteExpirationRelativeToNow = options.TicketLifetime,
                SlidingExpiration = options.SlidingExpiration,
            });
    }

    /// <inheritdoc />
    public async Task<AuthenticationTicket?> RetrieveAsync(string key)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);

        var protectedData = await cache.GetAsync(BuildCacheKey(key));
        if (protectedData is null)
        {
            return null;
        }

        var serialized = _protector.Unprotect(protectedData);
        return TicketSerializer.Default.Deserialize(serialized);
    }

    /// <inheritdoc />
    public Task RemoveAsync(string key)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        return cache.RemoveAsync(BuildCacheKey(key));
    }

    private static string BuildCacheKey(string key) => $"auth:ticket:{key}";
}

/// <summary>
/// Параметры хранения тикетов аутентификации.
/// </summary>
public sealed class TicketStoreOptions
{
    /// <summary>Полное время жизни тикета в кэше.</summary>
    public TimeSpan TicketLifetime { get; init; } = TimeSpan.FromHours(8);

    /// <summary>Продление при обращении: пользователь остаётся в системе, пока работает.</summary>
    public TimeSpan SlidingExpiration { get; init; } = TimeSpan.FromHours(1);
}
