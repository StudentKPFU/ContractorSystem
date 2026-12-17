namespace DispatchService.Domain.WorkOrders;

/// <summary>
/// Ссылка отчёта о выполнении на вложение File Storage.
/// </summary>
/// <remarks>
/// Внешнего ключа на File Storage нет: сервис хранит только идентификатор вложения.
/// </remarks>
public sealed class WorkCompletionAttachment
{
    private WorkCompletionAttachment()
    {
        // Для EF Core.
    }

    /// <summary>Идентификатор отчёта.</summary>
    public Guid CompletionId { get; private set; }

    /// <summary>Идентификатор вложения из File Storage.</summary>
    public Guid AttachmentId { get; private set; }

    internal static WorkCompletionAttachment Create(Guid completionId, Guid attachmentId)
    {
        ArgumentOutOfRangeException.ThrowIfEqual(completionId, Guid.Empty);
        ArgumentOutOfRangeException.ThrowIfEqual(attachmentId, Guid.Empty);

        return new WorkCompletionAttachment
        {
            CompletionId = completionId,
            AttachmentId = attachmentId,
        };
    }
}
