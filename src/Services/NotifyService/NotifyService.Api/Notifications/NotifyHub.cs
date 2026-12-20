using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using NotifyService.Application.Notifications;

namespace NotifyService.Api.Notifications;

/// <summary>SignalR-хаб уведомлений: клиенты получают только сигналы об изменении данных.</summary>
[Authorize]
public sealed class NotifyHub : Hub
{
    /// <inheritdoc />
    public override async Task OnConnectedAsync()
    {
        if (Context.User is { } user)
        {
            foreach (var group in RecipientGroups.ForUser(user))
            {
                await Groups.AddToGroupAsync(Context.ConnectionId, group);
            }
        }

        await base.OnConnectedAsync();
    }
}
