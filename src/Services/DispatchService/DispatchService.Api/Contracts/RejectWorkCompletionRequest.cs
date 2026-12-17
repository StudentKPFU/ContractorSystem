namespace DispatchService.Api.Contracts;

/// <summary>Тело запроса отклонения отчёта о выполнении.</summary>
public sealed class RejectWorkCompletionRequest
{
    /// <summary>Причина отклонения.</summary>
    public string? Comment { get; init; }
}
