using Contracts.Events;
using Contracts.Events.Catalog;
using Contracts.Events.Incident;
using Contracts.Messaging;
using Contracts.Messaging.Kafka;
using DispatchService.Application.Catalog;
using DispatchService.Application.Incidents;
using DispatchService.Application.Projections;
using DispatchService.Application.Options;
using DispatchService.Application.Persistence;
using DispatchService.Infrastructure.Catalog;
using DispatchService.Infrastructure.Persistence;
using DispatchService.Infrastructure.Projections;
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

        // Проекции справочников NSI: gRPC-клиент, сервисный токен и синхронизация.
        builder.Services.AddOptions<NsiOptions>()
            .Bind(builder.Configuration.GetSection(NsiOptions.SectionName))
            .ValidateOnStart();

        builder.Services.AddOptions<ServiceTokenOptions>()
            .Bind(builder.Configuration.GetSection(ServiceTokenOptions.SectionName));

        builder.Services.AddHttpClient();
        builder.Services.AddSingleton<IClientCredentialsTokenProvider>(provider =>
            new ClientCredentialsTokenProvider(
                provider.GetRequiredService<IHttpClientFactory>().CreateClient(),
                provider.GetRequiredService<Microsoft.Extensions.Options.IOptions<ServiceTokenOptions>>(),
                provider.GetRequiredService<Microsoft.Extensions.Logging.ILogger<ClientCredentialsTokenProvider>>()));

        builder.Services.AddSingleton(provider => Grpc.Net.Client.GrpcChannel.ForAddress(
            provider.GetRequiredService<Microsoft.Extensions.Options.IOptions<NsiOptions>>().Value.GrpcAddress));
        builder.Services.AddSingleton(provider => new Contracts.Nsi.Grpc.CatalogService.CatalogServiceClient(
            provider.GetRequiredService<Grpc.Net.Client.GrpcChannel>()));
        builder.Services.AddScoped<INsiSnapshotClient, GrpcNsiSnapshotClient>();
        builder.Services.AddScoped<INsiProjectionSynchronizer, NsiProjectionSynchronizer>();
        builder.Services.AddHostedService<NsiProjectionSyncService>();

        builder.Services.AddEventHandler<CatalogVersionPublishedV1, CatalogVersionPublishedHandler>();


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
