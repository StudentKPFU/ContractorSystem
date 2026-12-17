namespace DispatchService.Application.WorkOrders;

/// <summary>Чтение отображаемых имён для карточки и CityAdmin-списка.</summary>
public interface IWorkOrderDisplayQuery
{
    /// <summary>Имена сотрудников по идентификаторам.</summary>
    Task<IReadOnlyDictionary<Guid, string>> GetWorkerNamesAsync(
        IReadOnlyCollection<Guid> workerIds,
        CancellationToken cancellationToken);

    /// <summary>Названия бригад по идентификаторам.</summary>
    Task<IReadOnlyDictionary<Guid, string>> GetTeamNamesAsync(
        IReadOnlyCollection<Guid> teamIds,
        CancellationToken cancellationToken);

    /// <summary>Названия организаций по идентификаторам.</summary>
    Task<IReadOnlyDictionary<Guid, string>> GetOrganizationNamesAsync(
        IReadOnlyCollection<Guid> organizationIds,
        CancellationToken cancellationToken);
}
