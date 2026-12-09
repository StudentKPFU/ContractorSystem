using Contracts.Messaging;
using FileStorageService.Api.Middleware;
using FileStorageService.Api.Security;
using FileStorageService.Application.Abstractions;
using FileStorageService.Application.Attachments;
using FileStorageService.Application.Options;
using FileStorageService.Application.Storage;
using FileStorageService.Application.Uploads;
using FileStorageService.Infrastructure.Attachments;
using FileStorageService.Infrastructure.Persistence;
using FileStorageService.Infrastructure.Storage;
using FileStorageService.Infrastructure.Uploads;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using Minio;

namespace FileStorageService.Api;

/// <summary>
/// Точка входа сервиса File Storage.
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
        builder.Services.AddDbContext<FileStorageDbContext>((serviceProvider, options) =>
        {
            var configuration = serviceProvider.GetRequiredService<IConfiguration>();
            var connectionString = configuration.GetConnectionString("FilestorageDb")
                ?? throw new InvalidOperationException("Не задана строка подключения ConnectionStrings:FilestorageDb.");

            options.UseNpgsql(connectionString);
        });

        builder.Services.AddOutbox<FileStorageDbContext>(builder.Configuration);

        builder.Services.AddOptions<MinioOptions>()
            .Bind(builder.Configuration.GetSection(MinioOptions.SectionName))
            .Validate(options => !string.IsNullOrWhiteSpace(options.Endpoint), "Не задан Minio:Endpoint.")
            .Validate(options => !string.IsNullOrWhiteSpace(options.AccessKey), "Не задан Minio:AccessKey.")
            .Validate(options => !string.IsNullOrWhiteSpace(options.SecretKey), "Не задан Minio:SecretKey.")
            .Validate(options => !string.IsNullOrWhiteSpace(options.Bucket), "Не задан Minio:Bucket.")
            .Validate(options => options.UploadPolicyLifetime > TimeSpan.Zero, "Minio:UploadPolicyLifetime должен быть положительным.")
            .Validate(options => options.ViewUrlLifetime > TimeSpan.Zero, "Minio:ViewUrlLifetime должен быть положительным.")
            .ValidateOnStart();

        builder.Services.AddSingleton<IMinioClient>(serviceProvider =>
        {
            var options = serviceProvider.GetRequiredService<IOptions<MinioOptions>>().Value;

            return new MinioClient()
                .WithEndpoint(options.Endpoint)
                .WithCredentials(options.AccessKey, options.SecretKey)
                .WithSSL(options.UseSsl)
                .Build();
        });

        builder.Services.AddSingleton<IObjectStorage, MinioObjectStorage>();

        builder.Services.AddOptions<FileStorageOptions>()
            .Bind(builder.Configuration.GetSection(FileStorageOptions.SectionName))
            .Validate(options => options.MaxSizeBytes > 0, "FileStorage:MaxSizeBytes должен быть положительным.")
            .Validate(options => options.AllowedContentTypes.Length > 0, "FileStorage:AllowedContentTypes не должен быть пустым.")
            .Validate(options => options.MaxActiveUploadSessionsPerUser > 0, "FileStorage:MaxActiveUploadSessionsPerUser должен быть положительным.")
            .Validate(options => options.MaxStoredBytesPerUser > 0, "FileStorage:MaxStoredBytesPerUser должен быть положительным.")
            .Validate(options => options.CleanupInterval > TimeSpan.Zero, "FileStorage:CleanupInterval должен быть положительным.")
            .Validate(options => options.CleanupGracePeriod >= TimeSpan.Zero, "FileStorage:CleanupGracePeriod не может быть отрицательным.")
            .Validate(options => options.CleanupBatchSize > 0, "FileStorage:CleanupBatchSize должен быть положительным.")
            .ValidateOnStart();

        builder.Services.AddScoped<ICreateUploadHandler, CreateUploadHandler>();
        builder.Services.AddScoped<IConfirmUploadHandler, ConfirmUploadHandler>();
        builder.Services.AddScoped<IAttachmentUrlHandler, GetAttachmentUrlHandler>();
        builder.Services.AddScoped<CleanupExpiredUploadsHandler>();
        builder.Services.AddHostedService<ExpiredUploadCleanupService>();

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
        builder.Services.AddHttpContextAccessor();
        builder.Services.AddScoped<ICurrentUser, CurrentUser>();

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
                scope.ServiceProvider.GetRequiredService<FileStorageDbContext>().Database.Migrate();
            }
        }

        app.UseMiddleware<CorrelationMiddleware>();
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
