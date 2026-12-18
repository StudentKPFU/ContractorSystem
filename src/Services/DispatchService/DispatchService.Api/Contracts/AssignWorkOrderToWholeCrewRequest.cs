namespace DispatchService.Api.Contracts;

/// <summary>Тело запроса назначения наряда всей бригаде.</summary>
public sealed class AssignWorkOrderToWholeCrewRequest
{
    /// <summary>Идентификатор бригады.</summary>
    public Guid? TeamId { get; init; }
}
