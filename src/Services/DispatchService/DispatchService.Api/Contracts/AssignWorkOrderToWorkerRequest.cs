namespace DispatchService.Api.Contracts;

/// <summary>Тело запроса назначения наряда одному исполнителю.</summary>
public sealed class AssignWorkOrderToWorkerRequest
{
    /// <summary>Идентификатор исполнителя.</summary>
    public Guid? WorkerId { get; init; }
}
