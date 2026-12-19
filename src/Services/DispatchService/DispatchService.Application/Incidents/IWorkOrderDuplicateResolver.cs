namespace DispatchService.Application.Incidents;

/// <summary>
/// Определяет, является ли новый инцидент дубликатом уже существующего наряда.
/// </summary>
/// <remarks>
/// Реализация только выбирает наряд и не сохраняет связь: её добавляет вызывающий код
/// в своей транзакции. Текущие правила описаны в ADR-015. Другой метод разрешения
/// дубликатов подключается заменой реализации этого интерфейса.
/// </remarks>
public interface IWorkOrderDuplicateResolver
{
    /// <summary>Находит самый ранний подходящий активный наряд.</summary>
    /// <param name="incident">Снимок нового инцидента.</param>
    /// <param name="cancellationToken">Отмена операции.</param>
    /// <returns>Подходящий наряд либо <c>null</c>, если инцидент самостоятельный.</returns>
    Task<WorkOrderDuplicateMatch?> ResolveAsync(
        IncidentSnapshot incident,
        CancellationToken cancellationToken = default);
}
