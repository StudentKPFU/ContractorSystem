namespace DispatchService.Infrastructure.Sla;

/// <summary>
/// Позиция сканера нарушений SLA. Строка одновременно служит межрепликационной
/// блокировкой: сканер захватывает её через <c>FOR UPDATE SKIP LOCKED</c>.
/// </summary>
public sealed class SlaScanCursor
{
    /// <summary>Имя единственного сканера нарушений SLA.</summary>
    public const string ViolationScannerName = "sla-violation";

    /// <summary>Имя сканера — первичный ключ строки.</summary>
    public string ScannerName { get; private set; } = string.Empty;

    /// <summary>
    /// Верхняя граница последнего полностью обработанного окна сроков.
    /// <c>null</c> — сканер ещё не завершал цикл; будут проверены все истёкшие сроки.
    /// </summary>
    public DateTimeOffset? LastScannedDeadline { get; private set; }

    /// <summary>Момент последнего обновления курсора.</summary>
    public DateTimeOffset UpdatedAt { get; private set; }

    /// <summary>Двигает курсор вперёд; назад курсор не откатывается.</summary>
    /// <param name="windowEnd">Верхняя граница обработанного окна.</param>
    public void Advance(DateTimeOffset windowEnd)
    {
        if (LastScannedDeadline is null || windowEnd > LastScannedDeadline)
        {
            LastScannedDeadline = windowEnd;
        }

        UpdatedAt = windowEnd;
    }
}
