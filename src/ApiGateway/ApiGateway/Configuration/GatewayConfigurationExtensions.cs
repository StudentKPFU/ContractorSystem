using ApiGateway.Infrastructure;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Mvc;
using Microsoft.IdentityModel.Tokens;
using Yarp.ReverseProxy.Transforms.Builder;

namespace ApiGateway.Configuration;

/// <summary>
/// Сборка зависимостей шлюза: сессии в Redis, вход через Keycloak, проксирование YARP.
/// </summary>
/// <remarks>
/// Схема: браузер получает cookie с ключом тикета, сам тикет вместе с токенами лежит в Redis,
/// а <c>Authorization: Bearer</c> добавляется только на пути к внутренним сервисам
/// (<see cref="BearerTokenTransform"/>). Поэтому клиентские приложения, включая WASM,
/// обращаются исключительно к шлюзу и о токенах ничего не знают.
/// </remarks>
public static class GatewayConfigurationExtensions
{
    /// <summary>
    /// Регистрирует все зависимости шлюза.
    /// </summary>
    /// <param name="builder">Построитель приложения.</param>
    /// <returns>Тот же построитель для цепочки вызовов.</returns>
    public static WebApplicationBuilder AddGateway(this WebApplicationBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.Services.AddControllers();
        builder.Services.AddHttpClient();
        builder.Services.AddOptions<KeycloakOptions>()
            .Bind(builder.Configuration.GetSection(KeycloakOptions.SectionName))
            .ValidateOnStart();

        builder.Services.AddScoped<TokenRefreshService>();

        builder.AddSessionStore();
        builder.AddKeycloakAuthentication();
        builder.AddReverseProxyWithBearer();

        return builder;
    }

    private static void AddSessionStore(this WebApplicationBuilder builder)
    {
        var redis = builder.Configuration.GetConnectionString("Redis")
            ?? throw new InvalidOperationException("Не задана строка подключения ConnectionStrings:Redis.");

        builder.Services.AddStackExchangeRedisCache(options =>
        {
            options.Configuration = redis;
            options.InstanceName = "ApiGateway:";
        });

        // Ключи защиты данных должны быть общими для реплик шлюза: тикет, зашифрованный одной
        // репликой, обязана расшифровать любая другая. Каталог задаётся явно; без него ключи
        // живут в профиле пользователя и теряются при пересоздании контейнера.
        var dataProtection = builder.Services.AddDataProtection().SetApplicationName("ApiGateway");

        var keyStoragePath = builder.Configuration[$"{KeycloakOptions.SectionName}:{nameof(KeycloakOptions.DataProtectionPath)}"];
        if (!string.IsNullOrWhiteSpace(keyStoragePath))
        {
            dataProtection.PersistKeysToFileSystem(new DirectoryInfo(keyStoragePath));
        }

        builder.Services.AddSingleton(new TicketStoreOptions());
        builder.Services.AddSingleton<ITicketStore, DistributedSessionStore>();
    }

    private static void AddKeycloakAuthentication(this WebApplicationBuilder builder)
    {
        builder.Services.AddAuthorizationBuilder()
            .AddPolicy(AuthorizationPolicies.AuthenticatedUser, policy => policy.RequireAuthenticatedUser())
            .AddPolicy(AuthorizationPolicies.CityStaff,
                policy => policy.RequireRole(Roles.CityAdmin))
            .AddPolicy(AuthorizationPolicies.ContractorStaff,
                policy => policy.RequireRole(Roles.Dispatcher, Roles.Worker, Roles.Foreman));

        builder.Services
            .AddAuthentication(options =>
            {
                options.DefaultScheme = CookieAuthenticationDefaults.AuthenticationScheme;

                // Незалогиненный запрос уводим на вход в Keycloak, а не отвечаем кодом:
                // на MVP через шлюз ходят живые люди из браузера. RedirectUri при этом
                // запоминается и после входа возвращает ровно на запрошенный адрес.
                options.DefaultChallengeScheme = OpenIdConnectDefaults.AuthenticationScheme;
            })
            .AddCookie(CookieAuthenticationDefaults.AuthenticationScheme, options =>
            {
                options.Cookie.Name = "Gateway.Auth";
                options.Cookie.HttpOnly = true;
                options.Cookie.SameSite = SameSiteMode.Lax;
                options.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
                options.SlidingExpiration = true;
                options.ExpireTimeSpan = TimeSpan.FromHours(8);

                // API-запросам клиента нужен честный 401 problem+json, а не редирект на страницу
                // входа Keycloak: fetch после 302 получит HTML и не сможет его разобрать.
                // Навигационные запросы по-прежнему уводим в Keycloak.
                options.Events.OnRedirectToLogin = async context =>
                {
                    if (context.Request.Path.StartsWithSegments("/api"))
                    {
                        await WriteProblemAsync(
                            context.HttpContext,
                            StatusCodes.Status401Unauthorized,
                            "Требуется вход",
                            "Пользователь не аутентифицирован.");
                        return;
                    }

                    await context.HttpContext.ChallengeAsync(OpenIdConnectDefaults.AuthenticationScheme);
                };

                options.Events.OnRedirectToAccessDenied = async context =>
                {
                    if (context.Request.Path.StartsWithSegments("/api"))
                    {
                        await WriteProblemAsync(
                            context.HttpContext,
                            StatusCodes.Status403Forbidden,
                            "Доступ запрещён",
                            "Недостаточно прав для выполнения операции.");
                        return;
                    }

                    context.Response.StatusCode = StatusCodes.Status403Forbidden;
                };
            })
            .AddOpenIdConnect(OpenIdConnectDefaults.AuthenticationScheme, options =>
            {
                options.Authority = builder.Configuration["Keycloak:Authority"];
                options.ClientId = builder.Configuration["Keycloak:ClientId"];
                options.ClientSecret = builder.Configuration["Keycloak:ClientSecret"];
                options.ResponseType = "code";
                options.MapInboundClaims = false;

                // Локальный Keycloak работает по http; на стенде и в проде — только https.
                options.RequireHttpsMetadata = false;
                options.GetClaimsFromUserInfoEndpoint = true;
                options.SaveTokens = true;

                options.Scope.Clear();
                options.Scope.Add("openid");
                options.Scope.Add("profile");
                options.Scope.Add("offline_access");

                options.TokenValidationParameters = new TokenValidationParameters
                {
                    NameClaimType = "preferred_username",
                    RoleClaimType = Roles.ClaimType,
                };

                options.CallbackPath = "/signin-oidc";
                options.SignedOutCallbackPath = "/signout-callback-oidc";
                options.RemoteSignOutPath = "/signout-oidc";

                // После выхода из Keycloak возвращаем браузер на корень клиентского приложения:
                // оно само проверит сессию и предложит войти снова.
                options.SignedOutRedirectUri = "/";

                // Локальный стенд работает по http, а браузер выбрасывает cookie корреляции,
                // если она помечена Secure, и не отправляет её на кросс-сайтовый POST ответа
                // form_post. Поэтому в Development возвращаемся обычным GET-редиректом и
                // ослабляем cookie. В проде остаются строгие значения по умолчанию:
                // form_post (код не попадает в URL) и SameSite=None + Secure.
                if (builder.Environment.IsDevelopment())
                {
                    options.ResponseMode = "query";
                    options.CorrelationCookie.SameSite = SameSiteMode.Lax;
                    options.CorrelationCookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
                    options.NonceCookie.SameSite = SameSiteMode.Lax;
                    options.NonceCookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
                }

                options.Events = new OpenIdConnectEvents
                {
                    OnTokenValidated = context =>
                    {
                        // Момент истечения нужен, чтобы обновлять токен заранее, а не по 401.
                        var expiresIn = context.TokenEndpointResponse?.ExpiresIn;
                        if (int.TryParse(expiresIn, out var seconds))
                        {
                            var expiresAt = DateTimeOffset.UtcNow.AddSeconds(seconds);
                            context.Properties?.UpdateTokenValue("expires_at", expiresAt.ToString("o"));
                        }

                        return Task.CompletedTask;
                    },
                };
            });

        builder.Services
            .AddOptions<CookieAuthenticationOptions>(CookieAuthenticationDefaults.AuthenticationScheme)
            .PostConfigure<ITicketStore>((options, store) => options.SessionStore = store);
    }

    private static void AddReverseProxyWithBearer(this WebApplicationBuilder builder)
    {
        builder.Services
            .AddReverseProxy()
            .LoadFromConfig(builder.Configuration.GetSection("ReverseProxy"))
            .AddBearerTokenTransform();
    }

    private static Task WriteProblemAsync(HttpContext httpContext, int statusCode, string title, string detail)
    {
        httpContext.Response.StatusCode = statusCode;

        return httpContext.Response.WriteAsJsonAsync(
            new ProblemDetails { Status = statusCode, Title = title, Detail = detail },
            options: null,
            contentType: "application/problem+json");
    }
}

/// <summary>
/// Имена политик авторизации шлюза.
/// </summary>
/// <remarks>
/// Шлюз отсекает заведомо чужие запросы, чтобы не гонять их до сервиса, но окончательная
/// проверка прав и принадлежности объекта остаётся в самом сервисе: заголовок можно
/// подделать внутри периметра, а роль в токене — нет.
/// </remarks>
public static class AuthorizationPolicies
{
    /// <summary>Любой аутентифицированный пользователь.</summary>
    public const string AuthenticatedUser = "AuthenticatedUser";

    /// <summary>Сотрудники подрядных организаций.</summary>
    public const string ContractorStaff = "ContractorStaff";

    /// <summary>Сотрудники администрации города.</summary>
    public const string CityStaff = "CityStaff";
}

/// <summary>
/// Имена ролей realm и claim, в котором они приходят.
/// </summary>
public static class Roles
{
    /// <summary>Claim с ролями пользователя.</summary>
    public const string ClaimType = "roles";

    /// <summary>Житель: создаёт обращения и подтверждает устранение.</summary>
    public const string Resident = "Resident";

    /// <summary>Диспетчер организации.</summary>
    public const string Dispatcher = "Dispatcher";

    /// <summary>Исполнитель.</summary>
    public const string Worker = "Worker";

    /// <summary>Штатный бригадир.</summary>
    public const string Foreman = "Foreman";

    /// <summary>Администрация города.</summary>
    public const string CityAdmin = "CityAdmin";
}

