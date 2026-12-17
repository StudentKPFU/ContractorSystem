 namespace DispatchService.Api.Contracts;

/// <summary>Тело запроса отправки отчёта о выполнении работ.</summary>
public sealed class SubmitWorkCompletionRequest
{
    /// <summary>Идентификаторы вложений File Storage.</summary>
    public IReadOnlyList<Guid>? AttachmentIds { get; init; }

    /// <summary>Комментарий к отчёту.</summary>
    public string? Note { get; init; }
}
