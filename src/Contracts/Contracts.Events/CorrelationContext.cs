namespace Contracts.Events;

/// <summary>
/// Ambient-контекст сквозной корреляции.
/// </summary>
/// <remarks>
/// Идентификатор хранится в <see cref="AsyncLocal{T}"/> и переживает асинхронные вызовы
/// внутри одной операции. HTTP-слой вызывает <see cref="BeginScopeFromHeader"/> для значения
/// заголовка <c>X-Correlation-Id</c>, потребитель Kafka — <see cref="BeginScope(Guid)"/> со
/// значением из конверта входящего события.
/// </remarks>
public sealed class CorrelationContext : ICorrelationContext
{
    private static readonly AsyncLocal<Guid?> Ambient = new();

    /// <summary>
    /// Идентификатор текущей цепочки. Если цепочка не открыта, создаётся новый
    /// и сохраняется в текущем асинхронном потоке.
    /// </summary>
    public Guid CorrelationId => Ambient.Value ??= Guid.CreateVersion7();

    /// <summary>Идентификатор текущей цепочки либо <c>null</c>, если цепочка не открыта.</summary>
    public static Guid? Current => Ambient.Value;

    /// <summary>Открывает цепочку с заданным идентификатором.</summary>
    /// <param name="correlationId">Идентификатор цепочки.</param>
    /// <returns>Область, при завершении возвращающая предыдущее значение.</returns>
    public static IDisposable BeginScope(Guid correlationId)
    {
        var previous = Ambient.Value;
        Ambient.Value = correlationId;
        return new Scope(previous);
    }

    /// <summary>
    /// Открывает цепочку по значению заголовка. Неразбираемое значение заменяется новым
    /// идентификатором: внешний формат не должен ломать обработку.
    /// </summary>
    /// <param name="headerValue">Значение заголовка корреляции или входящего события.</param>
    /// <returns>Область, при завершении возвращающая предыдущее значение.</returns>
    public static IDisposable BeginScopeFromHeader(string? headerValue)
        => BeginScope(Guid.TryParse(headerValue, out var correlationId) ? correlationId : Guid.CreateVersion7());

    private sealed class Scope(Guid? previous) : IDisposable
    {
        private bool _disposed;

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            Ambient.Value = previous;
        }
    }
}
