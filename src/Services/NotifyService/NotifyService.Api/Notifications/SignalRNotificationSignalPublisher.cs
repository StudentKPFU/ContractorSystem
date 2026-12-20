using Microsoft.AspNetCore.SignalR;
using NotifyService.Application.Notifications;

namespace NotifyService.Api.Notifications;

/// <summary>Отправляет сигналы в SignalR-группы.</summary>
/// <param name="hubContext">Контекст хаба.</param>
public sealed class SignalRNotificationSignalPublisher(IHubContext<NotifyHub> hubContext)
    : INotificationSignalPublisher
{
    /// <summary>Имя метода SignalR для сигнала об изменении данных.</summary>
    public const string MethodName = "EntityChanged";

    /// <inheritdoc />
    public Task PublishAsync(
        IReadOnlyCollection<string> groups,
        NotificationSignal signal,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(groups);
        ArgumentNullException.ThrowIfNull(signal);

        return groups.Count == 0
            ? Task.CompletedTask
            : hubContext.Clients.Groups(groups).SendAsync(MethodName, signal, cancellationToken);
    }
}
