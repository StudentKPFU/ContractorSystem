using Contracts.Messaging;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using NSIService.Api.Catalog;
using NSIService.Api.Grpc;
using NSIService.Application.Catalog;
using NSIService.Infrastructure.Catalog;
using NSIService.Infrastructure.Persistence;

namespace NSIService.Api;

/// <summary>
/// Точка входа сервиса NSI.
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
        builder.Services.AddDbContext<NsiDbContext>((serviceProvider, options) =>
        {
            var configuration = serviceProvider.GetRequiredService<IConfiguration>();
            var connectionString = configuration.GetConnectionString("NsiDb")
                ?? throw new InvalidOperationException("Не задана строка подключения ConnectionStrings:NsiDb.");

            options.UseNpgsql(connectionString, npgsql => npgsql.UseNetTopologySuite());
        });

        builder.Services.AddOutbox<NsiDbContext>(builder.Configuration);

        builder.Services.AddScoped<ICatalogSnapshotSource, CatalogSnapshotSource>();
        builder.Services.AddScoped<ICatalogSnapshotService, CatalogSnapshotService>();
        builder.Services.AddScoped<ICatalogVersionPublisher, CatalogVersionPublisher>();

        // Размер партии стрима: единица транспорта, а не транзакции. Клиент копит партии
        // и применяет снимок одним коммитом.
        builder.Services.AddSingleton(new CatalogSnapshotStreamer(
            builder.Configuration.GetValue("Nsi:SnapshotBatchSize", 500)));
        builder.Services.AddGrpc();

        // Токен выпускает Keycloak: публикация версии доступна администрации города, снимки —
        // любому аутентифицированному участнику. Подпись и audience сервис проверяет сам.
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

        builder.Services.AddControllers();
        builder.Services.AddProblemDetails();
        builder.Services.AddOpenApi();
        builder.Services.AddHealthChecks();

        var app = builder.Build();

        // Миграции на старте — только там, где это явно включено (Development).
        // STUB-12: в деплое флаг должен быть выключен, миграции применяются отдельным шагом.
        using (var scope = app.Services.CreateScope())
        {
            var configuration = scope.ServiceProvider.GetRequiredService<IConfiguration>();

            if (configuration.GetValue<bool>("Database:AutoMigrate"))
            {
                scope.ServiceProvider.GetRequiredService<NsiDbContext>().Database.Migrate();
            }
        }

        app.UseAuthentication();
        app.UseAuthorization();

        if (app.Environment.IsDevelopment())
        {
            app.MapOpenApi();
        }

        app.MapHealthChecks("/health");
        app.MapControllers();
        app.MapGrpcService<CatalogGrpcService>();

        app.Run();
    }
}
