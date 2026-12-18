using Integration.Tests.Reports;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;

namespace Integration.Tests.Dispatch;

/// <summary>
/// Поднимает Dispatch API в памяти с реальной PostgreSQL.
/// </summary>
/// <remarks>
/// Аутентификация подменяется тестовой схемой, фоновые службы (Kafka, Outbox-публикатор,
/// синхронизация NSI) отключаются. База создаётся тестом и мигрирует при старте.
/// </remarks>
/// <param name="connectionString">Строка подключения к базе Dispatch.</param>
/// <param name="overrides">Дополнительные настройки для конкретного теста.</param>
internal sealed class DispatchApiFactory(
    string connectionString,
    IReadOnlyDictionary<string, string?>? overrides = null)
    : WebApplicationFactory<DispatchService.Api.Program>
{
    /// <inheritdoc />
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.UseEnvironment("Testing");

        var settings = new Dictionary<string, string?>
        {
            ["ConnectionStrings:DispatchDb"] = connectionString,
            ["Database:AutoMigrate"] = "true",
            ["Keycloak:Authority"] = "http://localhost:1/realms/test",
            ["Keycloak:Audience"] = "contractor-api",
            ["Kafka:BootstrapServers"] = "localhost:1",
            ["KafkaConsumer:GroupId"] = "dispatch-tests",
            ["Nsi:Enabled"] = "false",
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
                .AddScheme<AuthenticationSchemeOptions, TestAuthHandler>(
                    TestAuthHandler.SchemeName,
                    _ => { });

            services.RemoveAll<IHostedService>();
        });
    }
}
