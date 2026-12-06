using Contracts.Messaging.Inbox;
using Contracts.Messaging.Kafka;
using Contracts.Messaging.Outbox;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Contracts.Messaging;

/// <summary>
/// Регистрация механизмов обмена событиями в DI сервиса.
/// </summary>
public static class MessagingServiceCollectionExtensions
{
    /// <summary>
    /// Подключает запись в Outbox и фоновый публикатор.
    /// </summary>
    /// <remarks>
    /// Контекст базы сервиса должен содержать <see cref="OutboxMessage"/>: вызовите
    /// <see cref="ApplyOutboxConfiguration"/> в его <c>OnModelCreating</c>.
    /// </remarks>
    /// <typeparam name="TContext">Контекст базы сервиса.</typeparam>
    /// <param name="services">Коллекция сервисов.</param>
    /// <param name="configuration">Конфигурация приложения, из неё читаются настройки публикатора.</param>
    /// <returns>Та же коллекция для цепочки вызовов.</returns>
    public static IServiceCollection AddOutbox<TContext>(
        this IServiceCollection services,
        IConfiguration configuration)
        where TContext : DbContext
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        services.AddKafka(configuration);
        services.Configure<OutboxPublisherOptions>(configuration.GetSection(OutboxPublisherOptions.SectionName));

        services.TryAddSingleton<IEventTopicResolver, EventTopicResolver>();

        // Контекст сервиса регистрируется конкретным типом (например, DispatchDbContext),
        // поэтому базовый DbContext из контейнера не резолвится: создаём писателя явно.
        services.AddScoped<IOutboxWriter>(provider => new OutboxWriter(provider.GetRequiredService<TContext>()));

        services.AddHostedService<OutboxPublisher<TContext>>();

        return services;
    }

    /// <summary>
    /// Добавляет таблицу <c>outbox</c> в модель контекста сервиса.
    /// </summary>
    /// <param name="modelBuilder">Построитель модели EF Core.</param>
    /// <returns>Тот же построитель для цепочки вызовов.</returns>
    public static ModelBuilder ApplyOutboxConfiguration(this ModelBuilder modelBuilder)
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);
        return modelBuilder.ApplyConfiguration(new OutboxMessageConfiguration());
    }

    /// <summary>
    /// Добавляет таблицу <c>inbox</c> в модель контекста сервиса.
    /// </summary>
    /// <param name="modelBuilder">Построитель модели EF Core.</param>
    /// <returns>Тот же построитель для цепочки вызовов.</returns>
    public static ModelBuilder ApplyInboxConfiguration(this ModelBuilder modelBuilder)
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);
        return modelBuilder.ApplyConfiguration(new InboxMessageConfiguration());
    }
}
