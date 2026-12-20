using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.SignalR.Client;

namespace ContractorSystem.Web.Services;

/// <summary>
/// Подключение к SignalR-хабу Notify и рассылка сигналов об изменении данных.
/// </summary>
/// <remarks>
/// Токенов в браузере нет: подключение идёт на тот же origin через cookie-сессию шлюза,
/// шлюз сам добавляет Bearer для внутреннего сервиса. Сообщение — только сигнал
/// перечитать данные, без полезной нагрузки и тостов (ADR-024).
/// </remarks>
/// <param name="navigation">Навигация для определения адреса шлюза.</param>
public sealed class NotificationHubService(NavigationManager navigation) : IAsyncDisposable
{
    private HubConnection? _connection;
    private bool _starting;

    /// <summary>Событие изменения данных для подписанных экранов.</summary>
    public event Action<NotificationSignalDto>? EntityChanged;

    /// <summary>Устанавливает соединение с хабом, если оно ещё не установлено.</summary>
    /// <param name="cancellationToken">Отмена операции.</param>
    public async Task StartAsync(CancellationToken cancellationToken = default)
    {
        if (_connection is not null || _starting)
        {
            return;
        }

        _starting = true;

        try
        {
            var connection = new HubConnectionBuilder()
                .WithUrl(new Uri(new Uri(navigation.BaseUri), "api/notify/hub"))
                .WithAutomaticReconnect()
                .Build();

            connection.On<NotificationSignalDto>("EntityChanged", signal =>
            {
                if (signal is not null)
                {
                    EntityChanged?.Invoke(signal);
                }

                return Task.CompletedTask;
            });
            connection.Closed += _ =>
            {
                _connection = null;
                return Task.CompletedTask;
            };

            await connection.StartAsync(cancellationToken);
            _connection = connection;
        }
        finally
        {
            _starting = false;
        }
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        var connection = _connection;
        _connection = null;

        if (connection is not null)
        {
            await connection.DisposeAsync();
        }
    }
}
