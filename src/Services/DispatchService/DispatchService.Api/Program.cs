using Contracts.Events;
using Contracts.Events.Catalog;
using Contracts.Events.Incident;
using Contracts.Messaging;
using Contracts.Messaging.Kafka;
using DispatchService.Api.Middleware;
using DispatchService.Api.Security;
using DispatchService.Application.Abstractions;
using DispatchService.Application.Assignments;
using DispatchService.Application.Catalog;
using DispatchService.Application.Complaints;
using DispatchService.Application.Incidents;
using DispatchService.Application.ManualReviews;
using DispatchService.Application.Projections;
using DispatchService.Application.Routing;
using DispatchService.Application.Sla;
using DispatchService.Application.WorkOrders;
using DispatchService.Application.Persistence;
using DispatchService.Infrastructure.Catalog;
using DispatchService.Infrastructure.Assignments;
using DispatchService.Infrastructure.Incidents;
using DispatchService.Infrastructure.ManualReviews;
using DispatchService.Infrastructure.Persistence;
using DispatchService.Infrastructure.Projections;
using DispatchService.Infrastructure.Sla;
using DispatchService.Infrastructure.WorkOrders;
using MediatR;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;

namespace DispatchService.Api;

/// <summary>
/// Точка входа сервиса Dispatch.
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

        // Строка подключения читается при создании контекста, а не на старте: так тесты могут
        // подменить её своей конфигурацией.
        builder.Services.AddDbContext<DispatchDbContext>((serviceProvider, options) =>
        {
            var configuration = serviceProvider.GetRequiredService<IConfiguration>();
            var connectionString = configuration.GetConnectionString("DispatchDb")
                ?? throw new InvalidOperationException("Не задана строка подключения ConnectionStrings:DispatchDb.");

            options.UseNpgsql(connectionString, npgsql => npgsql.UseNetTopologySuite());
        });

        // Прикладные обработчики видят DbSet-ы и сами сохраняют изменения.
        builder.Services.AddScoped<IDispatchDbContext>(provider => provider.GetRequiredService<DispatchDbContext>());

        builder.Services.AddOutbox<DispatchDbContext>(builder.Configuration);
        builder.Services.AddScoped<IIncidentRoutingService, DispatchService.Infrastructure.Routing.FacilityRoutingService>();
        builder.Services.AddScoped<ISlaRuleResolver, SlaRuleResolver>();
        builder.Services.AddScoped<IWorkOrderCategoryLock, PostgresWorkOrderCategoryLock>();
        builder.Services.AddScoped<IWorkOrderDuplicateResolver, WorkOrderDuplicateResolver>();
        builder.Services.AddOptions<SlaScannerOptions>()
            .Bind(builder.Configuration.GetSection(SlaScannerOptions.SectionName))
            .Validate(options => options.PollInterval > TimeSpan.Zero, "SlaScanner:PollInterval must be positive.")
            .ValidateOnStart();
        builder.Services.AddScoped<SlaViolationScanner>();
        builder.Services.AddHostedService<SlaViolationScannerService>();
        builder.Services.AddScoped<IWorkOrderReadQuery, WorkOrderReadQuery>();
        builder.Services.AddScoped<IWorkOrderDisplayQuery, WorkOrderDisplayQuery>();
        builder.Services.AddScoped<IAssigneeRosterQuery, AssigneeRosterQuery>();
        builder.Services.AddScoped<WorkOrderAssignmentService>();
        builder.Services.AddScoped<WorkOrderExecutionService>();
        builder.Services.AddScoped<WorkOrderReviewService>();
        builder.Services.AddScoped<IManualReviewReadQuery, ManualReviewReadQuery>();
        builder.Services.AddScoped<ManualReviewService>();
        builder.Services.AddScoped<IManualReviewContractorDirectory, ManualReviewContractorDirectory>();
        builder.Services.AddMediatR(configuration =>
        {
            configuration.RegisterServicesFromAssembly(typeof(AcceptWorkOrderHandler).Assembly);
        });
        builder.Services.AddKafkaConsumer<DispatchDbContext>(builder.Configuration);
        builder.Services.AddEventHandler<IncidentCreatedV1, IncidentCreatedHandler>();
        builder.Services.AddEventHandler<ResidentDecisionReceivedV1, ResidentDecisionReceivedHandler>();

        // Проекции справочников NSI: gRPC-клиент и синхронизация. Канал — доверенная
        // внутренняя сеть: NSI слушает gRPC на localhost, сервисный токен не нужен.
        builder.Services.AddOptions<NsiOptions>()
            .Bind(builder.Configuration.GetSection(NsiOptions.SectionName))
            .ValidateOnStart();

        builder.Services.AddSingleton(provider => Grpc.Net.Client.GrpcChannel.ForAddress(
            provider.GetRequiredService<Microsoft.Extensions.Options.IOptions<NsiOptions>>().Value.GrpcAddress));
        builder.Services.AddSingleton(provider => new global::Contracts.Nsi.Grpc.CatalogService.CatalogServiceClient(
            provider.GetRequiredService<Grpc.Net.Client.GrpcChannel>()));
        builder.Services.AddScoped<INsiSnapshotClient, GrpcNsiSnapshotClient>();
        builder.Services.AddScoped<INsiProjectionSynchronizer, NsiProjectionSynchronizer>();
        builder.Services.AddHostedService<NsiProjectionSyncService>();

        builder.Services.AddEventHandler<CatalogVersionPublishedV1, CatalogVersionPublishedHandler>();

        // Токен выпускает Keycloak; сервис проверяет подпись, издателя и audience сам,
        // чтобы вызов мимо шлюза не проходил как доверенный.
        var keycloakAuthority = builder.Configuration["Keycloak:Authority"]
            ?? throw new InvalidOperationException("Не задан Keycloak:Authority.");

        builder.Services
            .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(options =>
            {
                options.Authority = keycloakAuthority;
                options.Audience = builder.Configuration["Keycloak:Audience"];
                options.RequireHttpsMetadata = false;
                options.MapInboundClaims = false;
                options.TokenValidationParameters = new TokenValidationParameters
                {
                    NameClaimType = "preferred_username",
                    RoleClaimType = "roles",
                };
            });

        builder.Services.AddAuthorization();
        builder.Services.AddHttpContextAccessor();
        builder.Services.AddScoped<ICurrentUser, CurrentUser>();
        builder.Services.AddControllers();
        builder.Services.AddProblemDetails();

        // Ошибки валидации модели тоже отдаём как problem+json с correlationId.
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
                scope.ServiceProvider.GetRequiredService<DispatchDbContext>().Database.Migrate();
            }
        }

        app.UseMiddleware<CorrelationMiddleware>();
        app.UseExceptionHandler();
        app.UseAuthentication();
        app.UseAuthorization();

        if (app.Environment.IsDevelopment())
        {
            app.MapOpenApi();
        }

        app.MapHealthChecks("/health");
        app.MapControllers();
        app.Run();
    }
}
