using Contracts.Messaging.Outbox;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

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

        services.Configure<OutboxPublisherOptions>(configuration.GetSection(OutboxPublisherOptions.SectionName));

        services.AddSingleton<IEventTopicResolver, EventTopicResolver>();
        services.AddScoped<IOutboxWriter, OutboxWriter>();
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
}
