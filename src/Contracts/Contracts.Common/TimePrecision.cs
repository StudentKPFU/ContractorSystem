namespace Contracts.Common;

/// <summary>
/// Нормализация моментов времени под точность PostgreSQL <c>timestamptz</c>.
/// </summary>
/// <remarks>
/// PostgreSQL хранит время с точностью до микросекунды, а <see cref="DateTimeOffset"/> —
/// с точностью до 100 наносекунд. Без обрезки значение из БД отличается от значения в памяти
/// на тики, что ломает сравнение снимков и повторную доставку.
/// </remarks>
public static class TimePrecision
{
    /// <summary>Обрезает момент времени до микросекунд.</summary>
    /// <param name="value">Момент времени.</param>
    /// <returns>Момент времени без долей микросекунды.</returns>
    public static DateTimeOffset TruncateToMicroseconds(this DateTimeOffset value)
        => new(value.Ticks - (value.Ticks % 10), value.Offset);
}
