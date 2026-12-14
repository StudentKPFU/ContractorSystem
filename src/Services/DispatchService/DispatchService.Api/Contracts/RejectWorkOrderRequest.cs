namespace DispatchService.Api.Contracts;

/// <summary>Тело запроса на отклонение наряда.</summary>
public sealed class RejectWorkOrderRequest
{
    /// <summary>Причина отказа.</summary>
    public string? Reason { get; init; }
}
