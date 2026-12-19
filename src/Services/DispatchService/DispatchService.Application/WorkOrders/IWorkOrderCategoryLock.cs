namespace DispatchService.Application.WorkOrders;

/// <summary>
/// Сериализует изменение состава инцидентов нарядов одной категории.
/// </summary>
/// <remarks>
/// Блокировка действует до конца текущей транзакции базы данных. Её берут перед поиском
/// дубликата и перед закрытием наряда: иначе дубликат может привязаться к наряду,
/// для которого событие закрытия уже сформировано. Без активной транзакции блокировка
/// не имеет смысла, поэтому реализация обязана это проверить.
/// </remarks>
public interface IWorkOrderCategoryLock
{
    /// <summary>Захватывает блокировку категории до конца текущей транзакции.</summary>
    /// <param name="categoryCode">Код категории инцидента.</param>
    /// <param name="cancellationToken">Отмена операции.</param>
    Task AcquireAsync(string categoryCode, CancellationToken cancellationToken = default);
}
