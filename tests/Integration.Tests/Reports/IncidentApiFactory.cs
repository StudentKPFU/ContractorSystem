using IncidentService.Infrastructure.Persistence;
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
/// </remarks>
/// <param name="connectionString">Строка подключения к базе Incident.</param>
/// <param name="kafkaBootstrapServers">Адрес брокера для публикатора.</param>
/// <param name="startBackgroundServices">Запускать ли фоновые службы (публикатор Outbox).</param>
internal sealed class IncidentApiFactory(
    string connectionString,
    string kafkaBootstrapServers,
    bool startBackgroundServices) : WebApplicationFactory<IncidentService.Api.Program>
{
    /// <summary>Очищает таблицы Incident между тестами.</summary>
    public async Task ResetDatabaseAsync()
    {
        await using var scope = Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<IncidentDbContext>();

        await dbContext.Database.ExecuteSqlRawAsync(
            "truncate table report_attachment, incident, report, outbox restart identity");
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
                ["Database:AutoMigrate"] = "true",
                ["Kafka:BootstrapServers"] = kafkaBootstrapServers,
                ["OutboxPublisher:PollInterval"] = "00:00:00.100",
                ["OutboxPublisher:BatchSize"] = "10",
            }));

        builder.ConfigureTestServices(services =>
        {
            if (!startBackgroundServices)
            {
                services.RemoveAll<IHostedService>();
            }
        });
    }
}
