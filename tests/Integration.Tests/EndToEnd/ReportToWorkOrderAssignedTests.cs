using System.Net;
using Contracts.Events;
using Contracts.Events.Incident;
using Contracts.Events.WorkOrder;
using Contracts.Messaging;
using Contracts.Messaging.Kafka;
using DispatchService.Application.Incidents;
using DispatchService.Application.Routing;
using DispatchService.Application.Sla;
using DispatchService.Application.WorkOrders;
using DispatchService.Infrastructure.Routing;
using DispatchService.Infrastructure.Sla;
using DispatchService.Infrastructure.Incidents;
using DispatchService.Application.Persistence;
using DispatchService.Domain.WorkOrders;
using DispatchService.Infrastructure.Persistence;
using IncidentService.Infrastructure.Persistence;
using Integration.Tests.Fixtures;
using Integration.Tests.Reports;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Xunit;

namespace Integration.Tests.EndToEnd;

/// <summary>
/// Сквозной путь скелета: HTTP-обращение жителя → инцидент → Kafka → наряд → <c>WorkOrderAssigned</c>.
/// </summary>
/// <remarks>
/// Это не S-10: шлюз и Keycloak не участвуют, обращения принимает сам Incident Service (заглушка
/// аутентификации по заголовку). Тест поднимает два сервиса в одном процессе, каждый со своей базой
/// внутри общего контейнера PostgreSQL, и общий брокер Kafka.
/// </remarks>
[Collection(MessagingCollection.Name)]
public sealed class ReportToWorkOrderAssignedTests(PostgresFixture postgres, KafkaFixture kafka) : IAsyncLifetime
{
    private static readonly Guid StubContractorId = Guid.Parse("018f0000-0000-7000-8000-000000000010");
    private static readonly Guid SlaRuleId = Guid.Parse("018f0000-0000-7000-8000-000000000030");

    private readonly string _groupId = $"skeleton-consumer-{Guid.CreateVersion7():N}";
    private readonly List<IHostedService> _dispatchServices = [];

    private IncidentApiFactory _incidentFactory = default!;
    private HttpClient _incidentClient = default!;
    private ServiceProvider? _dispatchProvider;
    private string _incidentDb = default!;
    private string _dispatchDb = default!;

    /// <inheritdoc />
    public async Task InitializeAsync()
    {
        var suffix = Guid.CreateVersion7().ToString("N");

        _incidentDb = await PostgresDatabase.CreateAsync(
            postgres.ConnectionString,
            $"incident_e2e_{suffix}",
            CancellationToken.None);

        _dispatchDb = await PostgresDatabase.CreateAsync(
            postgres.ConnectionString,
            $"dispatch_e2e_{suffix}",
            CancellationToken.None);

        await using (var dbContext = new DispatchDbContext(
                         new DbContextOptionsBuilder<DispatchDbContext>().UseNpgsql(_dispatchDb, npgsql => npgsql.UseNetTopologySuite()).Options))
        {
            await dbContext.Database.MigrateAsync();
            await SeedRoutingAsync(dbContext);
        }

        await StartDispatchAsync();

        _incidentFactory = new IncidentApiFactory(_incidentDb, kafka.BootstrapServers, startBackgroundServices: true);
        _incidentClient = _incidentFactory.CreateClient();

        // Категория проверяется по локальной проекции NSI — в тестах её заполняем вручную.
        await _incidentFactory.SeedCategoriesAsync();
    }

    /// <inheritdoc />
    public async Task DisposeAsync()
    {
        _incidentClient.Dispose();
        await _incidentFactory.DisposeAsync();

        foreach (var service in _dispatchServices)
        {
            await service.StopAsync(CancellationToken.None);
        }

        _dispatchServices.Clear();

        if (_dispatchProvider is not null)
        {
            await _dispatchProvider.DisposeAsync();
        }
    }

    [Fact]
    public async Task Report_BecomesWorkOrderAssignedEvent()
    {
        var residentId = Guid.CreateVersion7();
        var correlationId = Guid.CreateVersion7();

        var response = await ReportsApi.PostAsync(
            _incidentClient,
            residentId,
            Guid.CreateVersion7().ToString(),
            ReportsApi.CreateBody(),
            correlationId);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        var body = await ReportsApi.ReadAsync(response);

        var workOrder = await WaitForWorkOrderAsync(body.IncidentId);
        var incidentEventId = await ReadIncidentEventIdAsync();

        var received = await KafkaFixture.ConsumeUntilAsync(
            kafka.BootstrapServers,
            Topics.WorkOrderEvents,
            message => message.Message.Value.Contains(workOrder.Id.ToString(), StringComparison.Ordinal),
            CancellationToken.None);

        Assert.NotNull(received);
        Assert.Equal(workOrder.Id.ToString(), received.Message.Key);

        var assigned = EventSerializer.Deserialize<EventEnvelope<WorkOrderAssignedV1>>(received.Message.Value);

        Assert.Equal(EventTypeNames.WorkOrderAssigned, assigned.EventType);
        Assert.Equal(1, assigned.EventVersion);
        Assert.Equal(workOrder.Id, assigned.Payload.WorkOrderId);
        Assert.Equal(body.IncidentId, assigned.Payload.IncidentId);
        Assert.Equal(body.IncidentId, assigned.Payload.PrimaryIncidentId);
        Assert.Equal(StubContractorId, assigned.Payload.ContractorId);
        Assert.Equal(WorkOrderStatus.Assigned, workOrder.Status);
        Assert.Equal("PERM", workOrder.CityCode);
        Assert.NotNull(assigned.Payload.SlaInterval);
        Assert.Equal(workOrder.AssignedAt.AddMinutes(60), assigned.Payload.SlaInterval!.ReactionDeadline);

        // Одна цепочка: тот же correlationId, что пришёл в HTTP-заголовке, и causationId первого события.
        Assert.Equal(correlationId, assigned.CorrelationId);
        Assert.Equal(incidentEventId, assigned.CausationId);
    }

    private async Task StartDispatchAsync()
    {
        var services = new ServiceCollection();
        services.AddLogging(builder => builder.SetMinimumLevel(LogLevel.Warning));
        services.AddDbContext<DispatchDbContext>(options => options.UseNpgsql(_dispatchDb, npgsql => npgsql.UseNetTopologySuite()));

        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Kafka:BootstrapServers"] = kafka.BootstrapServers,
                ["KafkaConsumer:GroupId"] = _groupId,
                ["KafkaConsumer:MaxAttempts"] = "3",
                ["KafkaConsumer:RetryDelay"] = "00:00:00.100",
                ["KafkaConsumer:PollTimeout"] = "00:00:00.100",
                ["OutboxPublisher:PollInterval"] = "00:00:00.100",
                ["OutboxPublisher:BatchSize"] = "10",
            })
            .Build();

        services.AddOutbox<DispatchDbContext>(configuration);
        services.AddKafkaConsumer<DispatchDbContext>(configuration);
        services.AddScoped<IIncidentRoutingService, FacilityRoutingService>();
        services.AddScoped<ISlaRuleResolver, SlaRuleResolver>();
        services.AddScoped<IWorkOrderCategoryLock, PostgresWorkOrderCategoryLock>();
        services.AddScoped<IWorkOrderDuplicateResolver, WorkOrderDuplicateResolver>();
        services.AddScoped<IDispatchDbContext>(provider => provider.GetRequiredService<DispatchDbContext>());
        services.AddEventHandler<IncidentCreatedV1, IncidentCreatedHandler>();

        _dispatchProvider = services.BuildServiceProvider();
        _dispatchServices.AddRange(_dispatchProvider.GetServices<IHostedService>());

        foreach (var service in _dispatchServices)
        {
            await service.StartAsync(CancellationToken.None);
        }
    }

    /// <summary>
    /// Заводит проекции для маршрутизации: объект рядом с координатами обращения и ответственность WATER.
    /// </summary>
    private static async Task SeedRoutingAsync(DispatchDbContext dbContext)
    {
        var facilityId = Guid.Parse("018f0000-0000-7000-8000-000000000020");

        await dbContext.Database.ExecuteSqlInterpolatedAsync(
            $"insert into organization_type_projection (code, name, can_own_coverage, can_receive_from_dispatch, is_active) values ('ManagementCompany', 'УК', true, true, true) on conflict (code) do nothing");
        await dbContext.Database.ExecuteSqlInterpolatedAsync(
            $"insert into organization_projection (id, code, city_code, organization_type_code, legal_name, status, is_independent_crew) values ({StubContractorId}, 'ald', 'PERM', 'ManagementCompany', 'ООО АЛД', 'Active', false) on conflict (id) do nothing");
        await dbContext.Database.ExecuteSqlInterpolatedAsync(
            $"insert into facility_projection (id, city_code, asset_kind_code, name, latitude, longitude, location, is_active) values ({facilityId}, 'PERM', 'ApartmentBuilding', 'Дом', 55.75, 37.61, ST_SetSRID(ST_MakePoint(37.61, 55.75), 4326), true) on conflict (id) do nothing");
        await dbContext.Database.ExecuteSqlInterpolatedAsync(
            $"insert into facility_responsibility_projection (facility_id, category_code, valid_from, organization_id, priority, valid_to) values ({facilityId}, 'WATER', now() - interval '1 hour', {StubContractorId}, 0, null) on conflict do nothing");
        await dbContext.Database.ExecuteSqlInterpolatedAsync(
            $"insert into projection_state (scope, version, checksum, synced_at, row_count) values ('Facilities', 1, 'test', now(), 1) on conflict (scope) do update set version = 1");
        await dbContext.Database.ExecuteSqlInterpolatedAsync(
            $"insert into category_projection (code, name, parent_code, default_priority, duplicate_window_hours, duplicate_radius_meters, is_active) values ('WATER', 'Вода', null, 'Normal', 24, 150, true) on conflict (code) do nothing");
        await dbContext.Database.ExecuteSqlInterpolatedAsync(
            $"insert into sla_rule_projection (id, category_code, city_code, priority, reaction_minutes, resolution_minutes, is_active) values ({SlaRuleId}, 'WATER', 'PERM', 'Normal', 60, 480, true) on conflict (id) do nothing");
    }

    private async Task<WorkOrder> WaitForWorkOrderAsync(Guid incidentId)
    {
        var deadline = DateTimeOffset.UtcNow.AddSeconds(60);

        while (DateTimeOffset.UtcNow < deadline)
        {
            await using var dbContext = CreateDispatchContext();

            var workOrder = await dbContext.WorkOrders
                .AsNoTracking()
                .FirstOrDefaultAsync(item => item.PrimaryIncidentId == incidentId);

            if (workOrder is not null)
            {
                return workOrder;
            }

            await Task.Delay(TimeSpan.FromMilliseconds(100));
        }

        Assert.Fail($"Наряд для инцидента {incidentId} не создан за 60 секунд.");
        return default!;
    }

    private async Task<Guid> ReadIncidentEventIdAsync()
    {
        await using var dbContext = new IncidentDbContext(
            new DbContextOptionsBuilder<IncidentDbContext>().UseNpgsql(_incidentDb).Options);

        var outbox = await dbContext.Outbox.AsNoTracking().SingleAsync();
        var envelope = EventSerializer.Deserialize<EventEnvelope<IncidentCreatedV1>>(outbox.Payload);

        return envelope.EventId;
    }

    private DispatchDbContext CreateDispatchContext()
        => new(new DbContextOptionsBuilder<DispatchDbContext>().UseNpgsql(_dispatchDb, npgsql => npgsql.UseNetTopologySuite()).Options);
}
