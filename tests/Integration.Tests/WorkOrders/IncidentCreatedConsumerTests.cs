using System.Globalization;
using Confluent.Kafka;
using Confluent.Kafka.Admin;
using Contracts.Common;
using Contracts.Events;
using Contracts.Events.Incident;
using Contracts.Events.WorkOrder;
using Contracts.Messaging;
using Contracts.Messaging.Kafka;
using Contracts.Messaging.Outbox;
using DispatchService.Application.Incidents;
using DispatchService.Application.Routing;
using DispatchService.Application.Sla;
using DispatchService.Application.WorkOrders;
using DispatchService.Infrastructure.Routing;
using DispatchService.Infrastructure.Sla;
using DispatchService.Infrastructure.Incidents;
using DispatchService.Application.Persistence;
using DispatchService.Domain.WorkOrders;
using DispatchService.Domain.Reviews;
using DispatchService.Infrastructure.Persistence;
using Integration.Tests.Fixtures;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Xunit;

namespace Integration.Tests.WorkOrders;

/// <summary>
/// Проверяет обработку <c>IncidentCreated</c>: наряд создаётся один раз, с организацией-заглушкой
/// и снимком инцидента, и публикует <c>WorkOrderAssigned</c>.
/// </summary>
/// <remarks>
/// Каждый тест работает в собственных топиках и собственной consumer group. События маршрутизируются
/// тестовым резолвером: <c>IncidentCreated</c> — в топик инцидентов, <c>WorkOrderAssigned</c> — в топик
/// нарядов, как в конфигурации сервиса.
/// </remarks>
[Collection(MessagingCollection.Name)]
public sealed class IncidentCreatedConsumerTests(PostgresFixture postgres, KafkaFixture kafka) : IAsyncLifetime
{
    private static readonly Guid StubContractorId = Guid.Parse("018f0000-0000-7000-8000-000000000010");
    private static readonly Guid SlaRuleId = Guid.Parse("018f0000-0000-7000-8000-000000000030");

    private readonly string _incidentTopic = $"incident-consumer-{Guid.CreateVersion7():N}";
    private readonly string _workOrderTopic = $"work-order-consumer-{Guid.CreateVersion7():N}";
    private readonly string _groupId = $"dispatch-consumer-{Guid.CreateVersion7():N}";
    private readonly List<IHostedService> _hostedServices = [];

    private ServiceProvider? _provider;

    /// <inheritdoc />
    public async Task InitializeAsync()
    {
        await using (var dbContext = CreateContext())
        {
            await dbContext.Database.MigrateAsync();
            // Наряды из предыдущего теста не должны становиться кандидатами дубликата.
            await dbContext.Database.ExecuteSqlRawAsync("TRUNCATE TABLE work_order RESTART IDENTITY CASCADE");
            await SeedRoutingAsync(dbContext, StubContractorId);
        }

        await CreateTopicAsync(_incidentTopic);
        await CreateTopicAsync(_workOrderTopic);
    }

    /// <summary>
    /// Заводит проекции для маршрутизации: объект рядом с координатами тестового инцидента,
    /// ответственность по категории WATER и тип организации с правом получать наряд.
    /// </summary>
    private static async Task SeedRoutingAsync(DispatchDbContext dbContext, Guid contractorId)
    {
        var facilityId = Guid.Parse("018f0000-0000-7000-8000-000000000020");

        await dbContext.Database.ExecuteSqlInterpolatedAsync(
            $"insert into organization_type_projection (code, name, can_own_coverage, can_receive_from_dispatch, is_active) values ('ManagementCompany', 'УК', true, true, true) on conflict (code) do nothing");
        await dbContext.Database.ExecuteSqlInterpolatedAsync(
            $"insert into organization_projection (id, code, city_code, organization_type_code, legal_name, status, is_independent_crew) values ({contractorId}, 'ald', 'PERM', 'ManagementCompany', 'ООО АЛД', 'Active', false) on conflict (id) do nothing");
        await dbContext.Database.ExecuteSqlInterpolatedAsync(
            $"insert into facility_projection (id, city_code, asset_kind_code, name, latitude, longitude, location, is_active) values ({facilityId}, 'PERM', 'ApartmentBuilding', 'Дом', 55.75, 37.61, ST_SetSRID(ST_MakePoint(37.61, 55.75), 4326), true) on conflict (id) do nothing");
        await dbContext.Database.ExecuteSqlInterpolatedAsync(
            $"insert into facility_responsibility_projection (facility_id, category_code, valid_from, organization_id, priority, valid_to) values ({facilityId}, 'WATER', now() - interval '1 hour', {contractorId}, 0, null) on conflict do nothing");
        await dbContext.Database.ExecuteSqlInterpolatedAsync(
            $"insert into facility_responsibility_projection (facility_id, category_code, valid_from, organization_id, priority, valid_to) values ({facilityId}, 'NOSLA', now() - interval '1 hour', {contractorId}, 0, null) on conflict do nothing");
        await dbContext.Database.ExecuteSqlInterpolatedAsync(
            $"insert into projection_state (scope, version, checksum, synced_at, row_count) values ('Facilities', 1, 'test', now(), 1) on conflict (scope) do update set version = 1");
        await dbContext.Database.ExecuteSqlInterpolatedAsync(
            $"insert into category_projection (code, name, parent_code, default_priority, duplicate_window_hours, duplicate_radius_meters, is_active) values ('WATER', 'Вода', null, 'Normal', 24, 150, true) on conflict (code) do nothing");
        await dbContext.Database.ExecuteSqlInterpolatedAsync(
            $"insert into category_projection (code, name, parent_code, default_priority, duplicate_window_hours, duplicate_radius_meters, is_active) values ('NOSLA', 'Без норматива', null, 'Normal', 24, 150, true) on conflict (code) do nothing");
        await dbContext.Database.ExecuteSqlInterpolatedAsync(
            $"insert into sla_rule_projection (id, category_code, city_code, priority, reaction_minutes, resolution_minutes, is_active) values ({SlaRuleId}, 'WATER', 'PERM', 'Normal', 60, 480, true) on conflict (id) do nothing");
    }

    /// <inheritdoc />
    public async Task DisposeAsync()
    {
        foreach (var service in _hostedServices)
        {
            await service.StopAsync(CancellationToken.None);
        }

        _hostedServices.Clear();

        if (_provider is not null)
        {
            await _provider.DisposeAsync();
        }
    }

    [Fact]
    public async Task Consume_IncidentCreated_CreatesAssignedWorkOrderWithSnapshot()
    {
        await StartConsumerAsync();

        var envelope = CreateEnvelope();
        Produce(envelope);

        var workOrder = await WaitForWorkOrderAsync(envelope.Payload.IncidentId);

        Assert.Equal(envelope.Payload.IncidentId, workOrder.PrimaryIncidentId);
        Assert.Equal(envelope.Payload.CategoryCode, workOrder.CategoryCode);
        Assert.Equal(envelope.Payload.AddressText, workOrder.AddressText);
        Assert.Equal(envelope.Payload.AssetId, workOrder.AssetId);
        Assert.Equal(envelope.Payload.Latitude, workOrder.Latitude);
        Assert.Equal(envelope.Payload.Longitude, workOrder.Longitude);
        Assert.Equal(StubContractorId, workOrder.ContractorId);
        Assert.Equal("PERM", workOrder.CityCode);
        Assert.Equal(WorkOrderStatus.Assigned, workOrder.Status);
        Assert.Equal(1, workOrder.ProjectionVersion);
        Assert.Equal(1, workOrder.AssignmentVersion);

        var interval = Assert.Single(workOrder.SlaIntervals);

        Assert.Equal(1, interval.IntervalIndex);
        Assert.Equal(SlaRuleId, interval.SlaRuleId);
        Assert.Equal("Normal", interval.Priority);
        Assert.Equal(workOrder.AssignedAt, interval.StartedAt);
        Assert.Equal(workOrder.AssignedAt.AddMinutes(60), interval.ReactionDeadline);
        Assert.Equal(workOrder.AssignedAt.AddMinutes(480), interval.ResolutionDeadline);
        Assert.Equal(envelope.EventId, interval.TriggerEventId);

        await using var dbContext = CreateContext();

        var link = await dbContext.WorkOrderIncidents
            .AsNoTracking()
            .SingleAsync(item => item.WorkOrderId == workOrder.Id);

        Assert.Equal(envelope.Payload.IncidentId, link.IncidentId);
        Assert.Equal(envelope.Payload.CategoryCode, link.IncidentCategory);
        Assert.Equal(envelope.Payload.RegisteredAt, link.IncidentRegisteredAt);
        Assert.Equal(WorkOrderIncidentLinkType.Primary, link.LinkType);
        Assert.Equal(WorkOrderIncidentLinkedBy.System, link.LinkedBy);

        var inbox = await dbContext.Inbox
            .AsNoTracking()
            .SingleAsync(item => item.ConsumerName == _groupId && item.EventId == envelope.EventId);

        Assert.Equal(EventTypeNames.IncidentCreated, inbox.EventType);
    }

    [Fact]
    public async Task Consume_SameEventTwice_CreatesSingleWorkOrder()
    {
        await StartConsumerAsync();

        var envelope = CreateEnvelope();
        Produce(envelope);
        Produce(envelope);

        await WaitForWorkOrderAsync(envelope.Payload.IncidentId);

        // Даём потребителю время дочитать вторую доставку: эффекта быть не должно.
        await Task.Delay(TimeSpan.FromSeconds(1));

        await using var dbContext = CreateContext();

        var workOrders = await dbContext.WorkOrders
            .AsNoTracking()
            .CountAsync(item => item.PrimaryIncidentId == envelope.Payload.IncidentId);

        var links = await dbContext.WorkOrderIncidents
            .AsNoTracking()
            .CountAsync(item => item.IncidentId == envelope.Payload.IncidentId);

        Assert.Equal(1, workOrders);
        Assert.Equal(1, links);
    }

    [Fact]
    public async Task Consume_IncidentCreated_PublishesWorkOrderAssigned()
    {
        await StartConsumerAsync();

        var envelope = CreateEnvelope();
        Produce(envelope);

        var workOrder = await WaitForWorkOrderAsync(envelope.Payload.IncidentId);

        var received = await KafkaFixture.ConsumeUntilAsync(
            kafka.BootstrapServers,
            _workOrderTopic,
            message => message.Message.Value.Contains(workOrder.Id.ToString(), StringComparison.Ordinal),
            CancellationToken.None);

        Assert.NotNull(received);
        Assert.Equal(workOrder.Id.ToString(), received.Message.Key);

        var assigned = EventSerializer.Deserialize<EventEnvelope<WorkOrderAssignedV1>>(received.Message.Value);

        Assert.Equal(EventTypeNames.WorkOrderAssigned, assigned.EventType);
        Assert.Equal(1, assigned.EventVersion);
        Assert.Equal(workOrder.Id, assigned.Payload.WorkOrderId);
        Assert.Equal(envelope.Payload.IncidentId, assigned.Payload.IncidentId);
        Assert.Equal(envelope.Payload.IncidentId, assigned.Payload.PrimaryIncidentId);
        Assert.Equal(StubContractorId, assigned.Payload.ContractorId);
        Assert.Equal(workOrder.ProjectionVersion, assigned.Payload.ProjectionVersion);
        Assert.Equal(workOrder.AssignedAt, assigned.Payload.AssignedAt);
        Assert.Equal(envelope.CorrelationId, assigned.CorrelationId);
        Assert.Equal(envelope.EventId, assigned.CausationId);
        Assert.NotNull(assigned.Payload.SlaInterval);
        Assert.Equal(1, assigned.Payload.SlaInterval!.IntervalIndex);
        Assert.Equal(SlaRuleId, assigned.Payload.SlaInterval.SlaRuleId);
        Assert.Equal(workOrder.AssignedAt.AddMinutes(60), assigned.Payload.SlaInterval.ReactionDeadline);
        Assert.Equal(workOrder.AssignedAt.AddMinutes(480), assigned.Payload.SlaInterval.ResolutionDeadline);

        var outbox = await WaitForPublishedOutboxAsync(workOrder.Id);

        Assert.Equal(AggregateTypes.WorkOrder, outbox.AggregateType);
        Assert.Equal(EventTypeNames.WorkOrderAssigned, outbox.EventType);
        Assert.NotNull(outbox.PublishedAt);
    }

    [Fact]
    public async Task Consume_IncidentCreated_WithoutSlaRule_CreatesManualReview()
    {
        await StartConsumerAsync();

        var envelope = CreateEnvelope(categoryCode: "NOSLA");
        Produce(envelope);

        var workOrder = await WaitForWorkOrderAsync(envelope.Payload.IncidentId);

        Assert.Equal(WorkOrderStatus.ManualReview, workOrder.Status);
        Assert.Equal("PERM", workOrder.CityCode);
        Assert.Contains("SLA", workOrder.ManualReviewReason, StringComparison.Ordinal);
        Assert.Empty(workOrder.SlaIntervals);
        Assert.Null(workOrder.ActiveSlaInterval);

        await using var dbContext = CreateContext();

        var outbox = await dbContext.Outbox
            .AsNoTracking()
            .Where(item => item.AggregateId == workOrder.Id.ToString())
            .ToListAsync();

        var opened = Assert.Single(outbox);
        Assert.Equal(EventTypeNames.ManualReviewOpened, opened.EventType);
        Assert.Equal(
            ManualReviewKind.Other,
            (await dbContext.ManualReviews.AsNoTracking().SingleAsync()).Kind);
    }

    private async Task StartConsumerAsync()
    {
        var services = new ServiceCollection();
        services.AddLogging(builder => builder.SetMinimumLevel(LogLevel.Warning));
        services.AddDbContext<DispatchDbContext>(options => options.UseNpgsql(postgres.ConnectionString, npgsql => npgsql.UseNetTopologySuite()));

        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Kafka:BootstrapServers"] = kafka.BootstrapServers,
                ["KafkaConsumer:GroupId"] = _groupId,
                ["KafkaConsumer:MaxAttempts"] = "2",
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

        // Так же, как в Program: прикладной слой получает только DbSet-ы.
        services.AddScoped<IDispatchDbContext>(provider => provider.GetRequiredService<DispatchDbContext>());

        services.RemoveAll<IEventTopicResolver>();
        services.AddSingleton<IEventTopicResolver>(new TopicMapResolver(new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [EventTypeNames.IncidentCreated] = _incidentTopic,
            [EventTypeNames.WorkOrderAssigned] = _workOrderTopic,
        }));

        services.AddEventHandler<IncidentCreatedV1, IncidentCreatedHandler>();

        _provider = services.BuildServiceProvider();
        _hostedServices.AddRange(_provider.GetServices<IHostedService>());

        foreach (var service in _hostedServices)
        {
            await service.StartAsync(CancellationToken.None);
        }
    }

    private void Produce(EventEnvelope<IncidentCreatedV1> envelope)
    {
        using var producer = new ProducerBuilder<string, string>(new ProducerConfig
        {
            BootstrapServers = kafka.BootstrapServers,
        }).Build();

        producer.ProduceAsync(
                _incidentTopic,
                new Message<string, string>
                {
                    Key = envelope.Payload.IncidentId.ToString(),
                    Value = EventSerializer.Serialize(envelope),
                },
                CancellationToken.None)
            .GetAwaiter()
            .GetResult();
    }

    private async Task<WorkOrder> WaitForWorkOrderAsync(Guid incidentId)
    {
        var deadline = DateTimeOffset.UtcNow.AddSeconds(30);

        while (DateTimeOffset.UtcNow < deadline)
        {
            await using var dbContext = CreateContext();

            var workOrder = await dbContext.WorkOrders
                .AsNoTracking()
                .Include(item => item.SlaIntervals)
                .FirstOrDefaultAsync(item => item.PrimaryIncidentId == incidentId);

            if (workOrder is not null)
            {
                return workOrder;
            }

            await Task.Delay(TimeSpan.FromMilliseconds(100));
        }

        Assert.Fail($"Наряд для инцидента {incidentId} не создан за 30 секунд.");
        return default!;
    }

    private async Task<OutboxMessage> WaitForPublishedOutboxAsync(Guid workOrderId)
    {
        var aggregateId = workOrderId.ToString();
        var deadline = DateTimeOffset.UtcNow.AddSeconds(30);

        while (DateTimeOffset.UtcNow < deadline)
        {
            await using var dbContext = CreateContext();

            var message = await dbContext.Outbox
                .AsNoTracking()
                .FirstOrDefaultAsync(item => item.AggregateId == aggregateId);

            if (message?.PublishedAt is not null)
            {
                return message;
            }

            await Task.Delay(TimeSpan.FromMilliseconds(100));
        }

        Assert.Fail($"Событие WorkOrderAssigned для наряда {workOrderId} не опубликовано за 30 секунд.");
        return default!;
    }

    private async Task CreateTopicAsync(string topic)
    {
        using var adminClient = new AdminClientBuilder(new AdminClientConfig
        {
            BootstrapServers = kafka.BootstrapServers,
        }).Build();

        try
        {
            await adminClient.CreateTopicsAsync(
            [
                new TopicSpecification
                {
                    Name = topic,
                    NumPartitions = 1,
                    ReplicationFactor = 1,
                },
            ]);
        }
        catch (CreateTopicsException exception)
            when (exception.Results.TrueForAll(result => result.Error.Code == ErrorCode.TopicAlreadyExists))
        {
            // Топик уже есть — это не ошибка.
        }
    }

    private DispatchDbContext CreateContext()
        => new(new DbContextOptionsBuilder<DispatchDbContext>()
            .UseNpgsql(postgres.ConnectionString, npgsql => npgsql.UseNetTopologySuite())
            .Options);

    private static EventEnvelope<IncidentCreatedV1> CreateEnvelope(string categoryCode = "WATER")
        => EventEnvelope<IncidentCreatedV1>.Create(
            new IncidentCreatedV1
            {
                IncidentId = Guid.CreateVersion7(),
                ReportId = Guid.CreateVersion7(),
                ResidentId = Guid.CreateVersion7(),
                CategoryCode = categoryCode,
                AddressText = "Lenina 10",
                AssetId = null,
                Latitude = 55.75,
                Longitude = 37.61,
                AttachmentIds = [],
                // Incident Service создаёт события с точностью до микросекунд — повторяем это,
                // иначе значение в БД (timestamptz) и в событии разойдутся на тики.
                RegisteredAt = DateTimeOffset.UtcNow.TruncateToMicroseconds(),
            },
            correlationId: Guid.CreateVersion7());
}
