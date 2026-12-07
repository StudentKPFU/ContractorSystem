using System.Net.Http.Headers;
using Yarp.ReverseProxy.Transforms;
using Yarp.ReverseProxy.Transforms.Builder;

namespace ApiGateway.Infrastructure;

/// <summary>
/// Подставляет <c>Authorization: Bearer</c> в проксируемый запрос.
/// </summary>
/// <remarks>
/// Токен берётся из тикета аутентификации в Redis и никогда не попадает в браузер.
/// Трансформ выполняется для каждого запроса к кластеру сервисов: если access token истёк,
/// <see cref="TokenRefreshService"/> обновляет его до отправки.
/// </remarks>
public static class BearerTokenTransform
{
    /// <summary>
    /// Регистрирует трансформ подстановки токена.
    /// </summary>
    /// <param name="builder">Построитель трансформов YARP.</param>
    /// <returns>Тот же построитель для цепочки вызовов.</returns>
    public static IReverseProxyBuilder AddBearerTokenTransform(this IReverseProxyBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.AddTransforms(context =>
        {
            context.AddRequestTransform(async transformContext =>
            {
                var services = transformContext.HttpContext.RequestServices;
                var refreshService = services.GetRequiredService<TokenRefreshService>();
                var logger = services.GetRequiredService<ILogger<BearerTokenLog>>();

                var token = await refreshService.GetOrRefreshAccessTokenAsync(transformContext.HttpContext);

                if (string.IsNullOrEmpty(token))
                {
                    // Токена нет — запрос уйдёт без заголовка, и сервис ответит 401.
                    // Подменять ответ здесь нельзя: решение принимает сервис.
                    logger.LogDebug("В запросе к {Path} нет действующего токена.", transformContext.Path);
                    return;
                }

                transformContext.ProxyRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            });
        });

        return builder;
    }

    /// <summary>Маркерный тип для категории логирования трансформа.</summary>
    internal sealed class BearerTokenLog;
}
