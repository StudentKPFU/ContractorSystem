namespace DispatchService.Api.Contracts;

/// <summary>Тело запроса назначения части бригады с главным.</summary>
public sealed class AssignWorkOrderToTeamMembersRequest
{
    /// <summary>Идентификатор бригады.</summary>
    public Guid? TeamId { get; init; }

    /// <summary>Назначаемые исполнители, включая главного.</summary>
    public IReadOnlyList<Guid>? WorkerIds { get; init; }

    /// <summary>Идентификатор главного.</summary>
    public Guid? LeadWorkerId { get; init; }
}
