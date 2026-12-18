using Integration.Tests.Fixtures;
using Integration.Tests.Reports;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;

namespace Integration.Tests.Files;

/// <summary>
/// Поднимает File Storage API в памяти с реальными PostgreSQL и MinIO.
/// </summary>
/// <remarks>
/// Keycloak в тестах недоступен, поэтому схема аутентификации заменяется на
/// <see cref="TestAuthHandler"/>, а публикатор Outbox отключается: подтверждения загрузки
/// в A-01 ещё нет, Kafka не нужна.
/// </remarks>
/// <param name="connectionString">Строка подключения к базе File Storage.</param>
/// <param name="minioEndpoint">Адрес тестового MinIO на хосте.</param>
/// <param name="overrides">Дополнительные настройки для конкретного теста.</param>
internal sealed class FileStorageApiFactory(
    string connectionString,
    string minioEndpoint,
    IReadOnlyDictionary<string, string?>? overrides = null)
    : WebApplicationFactory<FileStorageService.Api.Program>
{
    /// <inheritdoc />
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.UseEnvironment("Testing");

        var settings = new Dictionary<string, string?>
        {
            ["ConnectionStrings:FilestorageDb"] = connectionString,
            ["Database:AutoMigrate"] = "true",
            ["Minio:Endpoint"] = minioEndpoint,
            ["Minio:AccessKey"] = MinioFixture.AccessKey,
            ["Minio:SecretKey"] = MinioFixture.SecretKey,
            ["Minio:Bucket"] = MinioFixture.Bucket,
            ["Minio:UseSsl"] = "false",
            ["Minio:UploadPolicyLifetime"] = "00:15:00",
            ["Minio:ViewUrlLifetime"] = "00:05:00",
            ["FileStorage:MaxSizeBytes"] = "10485760",
            ["FileStorage:MaxActiveUploadSessionsPerUser"] = "10",
            ["FileStorage:MaxStoredBytesPerUser"] = "104857600",

            // Настоящий JwtBearer в тестах не используется, но адрес нужен на старте.
            ["Keycloak:Authority"] = "http://localhost:1/realms/test",
            ["Keycloak:Audience"] = "contractor-api",
            ["Kafka:BootstrapServers"] = "localhost:1",
        };

        if (overrides is not null)
        {
            foreach (var (key, value) in overrides)
            {
                settings[key] = value;
            }
        }

        builder.ConfigureAppConfiguration((_, configuration) =>
            configuration.AddInMemoryCollection(settings));

        builder.ConfigureTestServices(services =>
        {
            services
                .AddAuthentication(TestAuthHandler.SchemeName)
                .AddScheme<AuthenticationSchemeOptions, TestAuthHandler>(TestAuthHandler.SchemeName, _ => { });

            // Публикатор Outbox и очистка в тестах не участвуют: Kafka и фоновая чистка не нужны.
            services.RemoveAll<IHostedService>();
        });
    }
}
