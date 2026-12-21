using System.Security.Claims;
using System.Threading.RateLimiting;
using Contracts.Events;
using Contracts.Events.WorkOrder;
using Contracts.Nsi.Grpc;
using Contracts.Messaging;
using Contracts.Messaging.Kafka;
using IncidentService.Api.Middleware;
using IncidentService.Api.Security;
using IncidentService.Application.Abstractions;
using IncidentService.Application.Catalog;
using IncidentService.Application.Incidents;
using IncidentService.Application.Reports;
using IncidentService.Infrastructure.Ai;
using IncidentService.Infrastructure.Catalog;
using IncidentService.Infrastructure.Incidents;
using IncidentService.Infrastructure.Persistence;
using IncidentService.Infrastructure.Reports;
using IncidentService.Infrastructure.WorkOrders;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace IncidentService.Api;

/// <summary>
/// Точка входа сервиса Incident.
/// </summary>
/// <remarks>
/// Класс не статический: <c>WebApplicationFactory&lt;Program&gt;</c> в интеграционных тестах
/// требует тип, который можно использовать как аргумент обобщения.
/// </remarks>
public sealed class Program
{
    /// <summary>Запускает сервис.</summary>
    /// <param name="args">Аргументы командной строки.</param>
    public static void Main(string[] args)
    {
        var builder = WebApplication.CreateBuilder(args);

        // Строка подключения читается при создании контекста, а не на старте: так интеграционные
        // тесты могут подменить её своей конфигурацией (WebApplicationFactory добавляет источники
        // уже после создания builder).
        builder.Services.AddDbContext<IncidentDbContext>((serviceProvider, options) =>
        {
            var configuration = serviceProvider.GetRequiredService<IConfiguration>();
            var connectionString = configuration.GetConnectionString("IncidentDb")
                ?? throw new InvalidOperationException("Не задана строка подключения ConnectionStrings:IncidentDb.");

            options.UseNpgsql(connectionString);
        });

        builder.Services.AddOutbox<IncidentDbContext>(builder.Configuration);

        builder.Services.AddHttpContextAccessor();
        builder.Services.AddScoped<ICurrentUser, CurrentUser>();

        // Токен выпускает Keycloak для клиента шлюза; шлюз проверяет сессию и передаёт токен
        // сервису в Authorization. Сервис проверяет подпись, издателя и audience сам, чтобы
        // вызов мимо шлюза не проходил как доверенный.
        var keycloakAuthority = builder.Configuration["Keycloak:Authority"]
            ?? throw new InvalidOperationException("Не задан Keycloak:Authority.");

        builder.Services
            .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(options =>
            {
                options.Authority = keycloakAuthority;
                options.Audience = builder.Configuration["Keycloak:Audience"];

                // Локальный Keycloak работает по http; на стенде и в проде — только https.
                options.RequireHttpsMetadata = false;

                // Клеймы остаются такими, какими их выдал Keycloak (sub, employeeId, roles).
                options.MapInboundClaims = false;
                options.TokenValidationParameters = new TokenValidationParameters
                {
                    NameClaimType = "preferred_username",
                    RoleClaimType = "roles",
                };
            });

        builder.Services.AddAuthorization();
        builder.Services.AddScoped<IRegisterReportHandler, RegisterReportHandler>();
        builder.Services.AddScoped<IIncidentReadQuery, IncidentReadQuery>();
        builder.Services.AddScoped<IResidentDecisionHandler, ResidentDecisionHandler>();

        // Локальная проекция категорий NSI: проверка категории при регистрации обращения.
        builder.Services.AddOptions<NsiCatalogOptions>()
            .Bind(builder.Configuration.GetSection(NsiCatalogOptions.SectionName))
            .ValidateOnStart();

        builder.Services.AddSingleton(provider => Grpc.Net.Client.GrpcChannel.ForAddress(
            provider.GetRequiredService<Microsoft.Extensions.Options.IOptions<NsiCatalogOptions>>().Value.GrpcAddress));
        builder.Services.AddSingleton(provider => new CatalogService.CatalogServiceClient(
            provider.GetRequiredService<Grpc.Net.Client.GrpcChannel>()));
        builder.Services.AddScoped<NsiCatalogClient>();
        builder.Services.AddScoped<IncidentService.Application.Catalog.ICategoryCatalog, CategoryCatalog>();
        builder.Services.AddHostedService<CategoryProjectionSyncService>();

        // Необязательная AI-подсказка категории. Внешний вызов делает только Infrastructure;
        // ключ приходит из окружения или user-secrets и в appsettings не хранится.
        builder.Services.AddOptions<CategorySuggestionOptions>()
            .Bind(builder.Configuration.GetSection(CategorySuggestionOptions.SectionName))
            .Validate(
                settings => Uri.TryCreate(settings.BaseUrl, UriKind.Absolute, out _),
                "CategorySuggestion:BaseUrl must be an absolute URI.")
            .Validate(
                settings => !string.IsNullOrWhiteSpace(settings.Model),
                "CategorySuggestion:Model must not be empty.")
            .Validate(
                settings => settings.Timeout > TimeSpan.Zero,
                "CategorySuggestion:Timeout must be positive.")
            .Validate(
                settings => settings.MaxRequestsPerMinute > 0,
                "CategorySuggestion:MaxRequestsPerMinute must be positive.")
            .Validate(
                settings => !settings.Enabled || !string.IsNullOrWhiteSpace(settings.ApiKey),
                "CategorySuggestion:ApiKey is required when CategorySuggestion:Enabled is true.")
            .ValidateOnStart();

        builder.Services.AddHttpClient<IReportCategoryAdvisor, DeepSeekReportCategoryAdvisor>(
            (provider, client) =>
            {
                var settings = provider.GetRequiredService<IOptions<CategorySuggestionOptions>>().Value;
                client.BaseAddress = new Uri($"{settings.BaseUrl.TrimEnd('/')}/");
                client.Timeout = settings.Timeout;
            });
        builder.Services.AddScoped<IReportCategorySuggestionHandler, ReportCategorySuggestionHandler>();

        // Статусы наряда приходят событием из Dispatch (ADR-006).
        builder.Services.AddKafkaConsumer<IncidentDbContext>(builder.Configuration);
        builder.Services.AddEventHandler<WorkOrderAssignedV1, WorkOrderAssignedHandler>();
        builder.Services.AddEventHandler<WorkOrderClosedV1, WorkOrderClosedHandler>();
        builder.Services.AddEventHandler<ManualReviewDecisionRecordedV1, ManualReviewDecisionRecordedHandler>();

        builder.Services.AddOptions<ComplaintWindowOptions>()
            .Bind(builder.Configuration.GetSection(ComplaintWindowOptions.SectionName))
            .Validate(
                options => options.PollInterval > TimeSpan.Zero,
                "ComplaintWindow:PollInterval must be positive.")
            .Validate(
                options => options.BatchSize is > 0 and <= 1000,
                "ComplaintWindow:BatchSize must be between 1 and 1000.")
            .ValidateOnStart();
        builder.Services.AddScoped<ComplaintWindowExpiryProcessor>();
        builder.Services.AddHostedService<ComplaintWindowExpiryService>();

        builder.Services.AddControllers();
        builder.Services.AddProblemDetails();
        builder.Services.AddRateLimiter(options =>
        {
            options.AddPolicy(CategorySuggestionRateLimitPolicy.Name, httpContext =>
            {
                var settings = httpContext.RequestServices
                    .GetRequiredService<IOptions<CategorySuggestionOptions>>()
                    .Value;
                var residentId = httpContext.User.FindFirstValue("sub");
                var partitionKey = !string.IsNullOrWhiteSpace(residentId)
                    ? $"resident:{residentId}"
                    : $"anonymous:{httpContext.Connection.RemoteIpAddress}";

                return RateLimitPartition.GetFixedWindowLimiter(
                    partitionKey,
                    _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = settings.MaxRequestsPerMinute,
                        Window = TimeSpan.FromMinutes(1),
                        QueueLimit = 0,
                        AutoReplenishment = true,
                    });
            });

            options.OnRejected = async (context, cancellationToken) =>
            {
                var problem = new ProblemDetails
                {
                    Status = StatusCodes.Status429TooManyRequests,
                    Title = "Слишком много запросов",
                    Detail = "Попробуйте подобрать категорию немного позже.",
                };
                problem.Extensions["correlationId"] = CorrelationContext.Current;

                await Results.Json(
                        problem,
                        contentType: "application/problem+json",
                        statusCode: StatusCodes.Status429TooManyRequests)
                    .ExecuteAsync(context.HttpContext);
            };
        });

        // Ошибки валидации модели тоже отдаём как problem+json с correlationId,
        // иначе клиент получает другой формат, чем в ручных 400.
        builder.Services.Configure<ApiBehaviorOptions>(options =>
            options.InvalidModelStateResponseFactory = context =>
            {
                var problem = new ValidationProblemDetails(context.ModelState)
                {
                    Status = StatusCodes.Status400BadRequest,
                    Title = "Ошибка валидации запроса",
                };

                problem.Extensions["correlationId"] = CorrelationContext.Current;

                return new BadRequestObjectResult(problem)
                {
                    ContentTypes = { "application/problem+json" },
                };
            });

        builder.Services.AddOpenApi();
        builder.Services.AddHealthChecks();

        var app = builder.Build();

        // Миграции на старте — только там, где это явно включено (Development).
        // Конфигурация берётся после Build: тесты добавляют свои источники на этом этапе.
        // STUB-12: в деплое флаг должен быть выключен, миграции применяются отдельным шагом.
        using (var scope = app.Services.CreateScope())
        {
            var configuration = scope.ServiceProvider.GetRequiredService<IConfiguration>();

            if (configuration.GetValue<bool>("Database:AutoMigrate"))
            {
                scope.ServiceProvider.GetRequiredService<IncidentDbContext>().Database.Migrate();
            }
        }

        app.UseMiddleware<CorrelationMiddleware>();
        app.UseExceptionHandler();

        app.UseAuthentication();
        app.UseAuthorization();
        app.UseRateLimiter();

        if (app.Environment.IsDevelopment())
        {
            app.MapOpenApi();
        }

        app.MapHealthChecks("/health");
        app.MapControllers();

        app.Run();
    }
}
