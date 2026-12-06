using Contracts.Events;
using Contracts.Messaging.Inbox;
using Contracts.Messaging.Outbox;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Contracts.Messaging.Kafka;

/// <summary>
/// Регистрация подключения к Kafka, потребителя и обработчиков событий.
/// </summary>
public static class KafkaServiceCollectionExtensions
{
    /// <summary>
    /// Подключает общие настройки Kafka и продюсера. Вызывается из <c>AddOutbox</c> и
    /// <c>AddKafkaConsumer</c>, поэтому повторный вызов безопасен.
    /// </summary>
    /// <param name="services">Коллекция сервисов.</param>
    /// <param name="configuration">Конфигурация приложения.</param>
    /// <returns>Та же коллекция для цепочки вызовов.</returns>
    public static IServiceCollection AddKafka(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        services.Configure<KafkaOptions>(configuration.GetSection(KafkaOptions.SectionName));
        services.TryAddSingleton<KafkaProducer>();

        return services;
    }

    /// <summary>
    /// Подключает потребителя: таблицу <c>inbox</c> для дедупликации, чтение топиков и фоновую службу.
    /// </summary>
    /// <remarks>
    /// Потребитель один на сервис и подписывается на все топики, которые дают обработчики,
    /// зарегистрированные через <see cref="AddEventHandler{TPayload,THandler}"/>.
    /// Запускать по потребителю на каждый тип события нельзя: участники одной consumer group
    /// поделят партиции, и каждый увидит только часть сообщений.
    /// </remarks>
    /// <typeparam name="TContext">Контекст базы сервиса с таблицей <c>inbox</c>.</typeparam>
    /// <param name="services">Коллекция сервисов.</param>
    /// <param name="configuration">Конфигурация приложения.</param>
    /// <returns>Та же коллекция для цепочки вызовов.</returns>
    public static IServiceCollection AddKafkaConsumer<TContext>(
        this IServiceCollection services,
        IConfiguration configuration)
        where TContext : DbContext
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        services.AddKafka(configuration);
        services.Configure<KafkaConsumerOptions>(configuration.GetSection(KafkaConsumerOptions.SectionName));

        services.TryAddSingleton<IEventTopicResolver, EventTopicResolver>();
        services.AddScoped<IInboxGuard, InboxGuard<TContext>>();
        services.AddHostedService<KafkaEventConsumer<TContext>>();

        return services;
    }

    /// <summary>
    /// Регистрирует обработчик события.
    /// </summary>
    /// <remarks>
    /// Тип и версия события берутся из контракта тела: <c>TPayload.EventType</c> определяет,
    /// какие сообщения попадют в обработчик и на какой топик подписывается потребитель.
    /// </remarks>
    /// <typeparam name="TPayload">Контракт тела события.</typeparam>
    /// <typeparam name="THandler">Обработчик.</typeparam>
    /// <param name="services">Коллекция сервисов.</param>
    /// <returns>Та же коллекция для цепочки вызовов.</returns>
    public static IServiceCollection AddEventHandler<TPayload, THandler>(this IServiceCollection services)
        where TPayload : class, IEventContract
        where THandler : class, IEventHandler<TPayload>
    {
        ArgumentNullException.ThrowIfNull(services);

        services.TryAddScoped<IEventHandler<TPayload>, THandler>();
        services.TryAddScoped<EventHandlerAdapter<TPayload>>();
        services.AddSingleton(new EventHandlerDescriptor(TPayload.EventType, typeof(EventHandlerAdapter<TPayload>)));

        return services;
    }
}
