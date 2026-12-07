using Contracts.Events;
using Contracts.Events.Incident;
using Contracts.Messaging;
using Contracts.Messaging.Kafka;
using DispatchService.Application.Incidents;
using DispatchService.Application.Options;
using DispatchService.Application.Persistence;
using DispatchService.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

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

            options.UseNpgsql(connectionString);
        });

        // Обработчики прикладного слоя видят только DbSet-ы и не могут закоммитить транзакцию.
        builder.Services.AddScoped<IDispatchDbContext>(provider => provider.GetRequiredService<DispatchDbContext>());

        builder.Services.AddOptions<DispatchOptions>()
            .Bind(builder.Configuration.GetSection(DispatchOptions.SectionName))
            .Validate(
                options => options.StubContractorId is { } contractorId && contractorId != Guid.Empty,
                "Не задан Dispatch:StubContractorId — организация-заглушка для назначения нарядов.")
            .Validate(
                options => options.StubProjectionVersion >= 1,
                "Dispatch:StubProjectionVersion должен быть не меньше 1: контракт WorkOrderAssigned требует projectionVersion >= 1.")
            .ValidateOnStart();

        builder.Services.AddOutbox<DispatchDbContext>(builder.Configuration);
        builder.Services.AddKafkaConsumer<DispatchDbContext>(builder.Configuration);
        builder.Services.AddEventHandler<IncidentCreatedV1, IncidentCreatedHandler>();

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

        if (app.Environment.IsDevelopment())
        {
            app.MapOpenApi();
        }

        app.MapHealthChecks("/health");
        app.Run();
    }
}
