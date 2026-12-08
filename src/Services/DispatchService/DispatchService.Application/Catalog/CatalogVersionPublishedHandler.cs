using Contracts.Events;
using Contracts.Events.Catalog;
using Contracts.Messaging.Kafka;
using DispatchService.Application.Projections;

namespace DispatchService.Application.Catalog;

/// <summary>
/// Реакция на публикацию новой версии справочника NSI.
/// </summary>
/// <remarks>
/// Событие только сигналит: содержимое забирается снимком через gRPC (ADR-003).
/// Идемпотентность обеспечивается версией в <c>projection_state</c>, а повторная доставка
/// отсекается Inbox до вызова обработчика.
/// </remarks>
/// <param name="synchronizer">Синхронизация проекций.</param>
public sealed class CatalogVersionPublishedHandler(INsiProjectionSynchronizer synchronizer)
    : IEventHandler<CatalogVersionPublishedV1>
{
    /// <inheritdoc />
    public Task HandleAsync(EventEnvelope<CatalogVersionPublishedV1> envelope, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(envelope);

        return synchronizer.SynchronizeAsync(envelope.Payload.Scope, cancellationToken);
    }
}
