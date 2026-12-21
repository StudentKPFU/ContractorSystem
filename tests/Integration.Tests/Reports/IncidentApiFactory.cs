using IncidentService.Application.Catalog;
using IncidentService.Application.Reports;
using IncidentService.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;

namespace Integration.Tests.Reports;

/// <summary>
/// Поднимает Incident Service в памяти с реальными PostgreSQL и Kafka.
/// </summary>
/// <remarks>
/// Строка подключения и адрес брокера подставляются в конфигурацию, миграции применяются
/// на старте флагом <c>Database:AutoMigrate</c>. Фоновые службы можно отключить: тестам API
/// не нужен публикатор, а без Kafka он засыпал бы лог ошибками подключения.
/// Строка подключения передаётся отдельно, чтобы тест мог использовать свою базу в контейнере.
/// Аутентификация подменяется тестовой схемой: настоящий JwtBearer требует доступного Keycloak.
/// </remarks>
/// <param name="connectionString">Строка подключения к базе Incident.</param>
/// <param name="kafkaBootstrapServers">Адрес брокера для публикатора.</param>
/// <param name="startBackgroundServices">Запускать ли фоновые службы (публикатор Outbox).</param>
/// <param name="categoryAdvisor">Подмена обращения к языковой модели для тестов подсказки категории.</param>
/// <param name="categorySuggestionEnabled">Включает AI-подсказку в тестовой конфигурации.</param>
/// <param name="categorySuggestionMaxRequestsPerMinute">Лимит запросов подсказки на жителя в минуту.</param>
/// <param name="categoryCatalog">Подмена проекции категорий для тестов без базы данных.</param>
/// <param name="migrateDatabase">Применять ли миграции при старте тестового приложения.</param>
internal sealed class IncidentApiFactory(
    string connectionString,
    string kafkaBootstrapServers,
    bool startBackgroundServices,
    IReportCategoryAdvisor? categoryAdvisor = null,
    bool categorySuggestionEnabled = false,
    int categorySuggestionMaxRequestsPerMinute = 5,
    ICategoryCatalog? categoryCatalog = null,
    bool migrateDatabase = true) : WebApplicationFactory<IncidentService.Api.Program>
{
    /// <summary>Очищает таблицы Incident между тестами.</summary>
    public async Task ResetDatabaseAsync()
    {
        await using var scope = Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<IncidentDbContext>();

        await dbContext.Database.ExecuteSqlRawAsync(
            "truncate table resident_decision, incident_complaint_window, report_attachment, incident, report, outbox restart identity");

        await SeedCategoriesAsync();
    }

    /// <summary>
    /// Заводит категории в локальной проекции: в тестах синхронизировать её нечем,
    /// а регистрация обращения проверяет категорию по этой таблице.
    /// </summary>
    public async Task SeedCategoriesAsync()
    {
        await using var scope = Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<IncidentDbContext>();

        await dbContext.Database.ExecuteSqlRawAsync(
            "insert into category_projection (code, name, is_active) values ('WATER', 'Вода', true), ('HEATING', 'Отопление', true) on conflict (code) do update set is_active = true");
    }

    /// <inheritdoc />
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.UseEnvironment("Testing");

        builder.ConfigureAppConfiguration((_, configuration) =>
            configuration.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:IncidentDb"] = connectionString,
                ["Database:AutoMigrate"] = migrateDatabase ? "true" : "false",
                ["Kafka:BootstrapServers"] = kafkaBootstrapServers,

                // Потребитель статусов наряда стартует вместе с сервисом: без группы он падает.
                ["KafkaConsumer:GroupId"] = "incident-tests",
                ["KafkaConsumer:AutoOffsetReset"] = "Earliest",
                ["OutboxPublisher:PollInterval"] = "00:00:00.100",
                ["OutboxPublisher:BatchSize"] = "10",

                // Настоящий JwtBearer в тестах не используется: Keycloak недоступен, а метаданные
                // он запрашивает при первом же запросе с токеном. Адрес всё равно нужен,
                // потому что сервис проверяет его наличие при старте.
                ["Keycloak:Authority"] = "http://localhost:1/realms/test",
                ["Keycloak:Audience"] = "contractor-api",

                ["CategorySuggestion:Enabled"] = categorySuggestionEnabled ? "true" : "false",
                ["CategorySuggestion:BaseUrl"] = "https://api.deepseek.test/",
                ["CategorySuggestion:Model"] = "deepseek-flash",
                ["CategorySuggestion:ApiKey"] = "test-api-key",
                ["CategorySuggestion:Timeout"] = "00:00:02",
                ["CategorySuggestion:MaxRequestsPerMinute"] =
                    categorySuggestionMaxRequestsPerMinute.ToString(System.Globalization.CultureInfo.InvariantCulture),
            }));

        builder.ConfigureTestServices(services =>
        {
            // Схема, которая собирает пользователя из заголовка теста вместо проверки токена.
            services
                .AddAuthentication(TestAuthHandler.SchemeName)
                .AddScheme<AuthenticationSchemeOptions, TestAuthHandler>(TestAuthHandler.SchemeName, _ => { });

            if (!startBackgroundServices)
            {
                services.RemoveAll<IHostedService>();
            }

            if (categoryAdvisor is not null)
            {
                services.RemoveAll<IReportCategoryAdvisor>();
                services.AddSingleton(categoryAdvisor);
            }

            if (categoryCatalog is not null)
            {
                services.RemoveAll<ICategoryCatalog>();
                services.AddSingleton(categoryCatalog);
            }
        });
    }
}
