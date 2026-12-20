namespace DispatchService.Domain.WorkOrders;

/// <summary>
/// Отчёт о выполнении работ по наряду.
/// </summary>
/// <remarks>
/// Отчёт является снимком: вложения хранятся только идентификаторами File Storage,
/// их содержимое и права проверяются вне Dispatch (STUB-28).
/// </remarks>
public sealed class WorkCompletion
{
    /// <summary>Максимальное количество вложений в отчёте.</summary>
    public const int MaxAttachments = 20;

    /// <summary>Максимальная длина комментария к отчёту.</summary>
    public const int MaxNoteLength = 2000;

    private readonly List<WorkCompletionAttachment> _attachments = [];

    private WorkCompletion()
    {
        // Для EF Core.
    }

    /// <summary>Идентификатор отчёта.</summary>
    public Guid Id { get; private set; }

    /// <summary>Наряд, к которому относится отчёт.</summary>
    public Guid WorkOrderId { get; private set; }

    /// <summary>Сотрудник, отправивший отчёт.</summary>
    public Guid SubmittedBy { get; private set; }

    /// <summary>Главный группы или штатный бригадир; <c>null</c> для одиночного исполнителя.</summary>
    public Guid? LeadWorkerId { get; private set; }

    /// <summary>Комментарий к отчёту.</summary>
    public string? Note { get; private set; }

    /// <summary>Состояние отчёта.</summary>
    public WorkCompletionStatus Status { get; private set; }

    /// <summary>Сотрудник, проверивший отчёт; заполняется W-10.</summary>
    public Guid? ReviewedBy { get; private set; }

    /// <summary>Комментарий отклонения; заполняется W-10.</summary>
    public string? RejectionComment { get; private set; }

    /// <summary>Момент проверки; заполняется W-10.</summary>
    public DateTimeOffset? ReviewedAt { get; private set; }

    /// <summary>Момент отправки отчёта.</summary>
    public DateTimeOffset SubmittedAt { get; private set; }

    /// <summary>Вложения отчёта.</summary>
    public IReadOnlyCollection<WorkCompletionAttachment> Attachments => _attachments;

    /// <summary>Идентификаторы вложений в детерминированном порядке.</summary>
    public IReadOnlyList<Guid> AttachmentIds => [.. _attachments
        .OrderBy(attachment => attachment.AttachmentId)
        .Select(attachment => attachment.AttachmentId)];

    /// <summary>
    /// Создаёт отправленный отчёт о выполнении.
    /// </summary>
    /// <param name="workOrderId">Наряд.</param>
    /// <param name="submittedBy">Сотрудник, отправивший отчёт.</param>
    /// <param name="leadWorkerId">Главный/бригадир, если есть.</param>
    /// <param name="note">Комментарий; пустой нормализуется в <c>null</c>.</param>
    /// <param name="attachmentIds">Идентификаторы вложений File Storage.</param>
    /// <param name="submittedAt">Момент отправки.</param>
    /// <returns>Новый отчёт в состоянии <see cref="WorkCompletionStatus.Submitted"/>.</returns>
    /// <exception cref="ArgumentException">Нарушен инвариант отчёта.</exception>
    public static WorkCompletion Submit(
        Guid workOrderId,
        Guid submittedBy,
        Guid? leadWorkerId,
        string? note,
        IReadOnlyCollection<Guid> attachmentIds,
        DateTimeOffset submittedAt)
    {
        ArgumentOutOfRangeException.ThrowIfEqual(workOrderId, Guid.Empty);
        ArgumentOutOfRangeException.ThrowIfEqual(submittedBy, Guid.Empty);
        ArgumentNullException.ThrowIfNull(attachmentIds);

        if (leadWorkerId == Guid.Empty)
        {
            throw new ArgumentException("Идентификатор главного не может быть пустым.", nameof(leadWorkerId));
        }

        var normalizedNote = NormalizeNote(note);
        var normalizedAttachmentIds = attachmentIds
            .OrderBy(attachmentId => attachmentId)
            .ToArray();

        if (normalizedAttachmentIds.Length == 0)
        {
            throw new ArgumentException("Отчёт должен содержать хотя бы одно вложение.", nameof(attachmentIds));
        }

        if (normalizedAttachmentIds.Length > MaxAttachments)
        {
            throw new ArgumentException(
                $"В отчёте допустимо не больше {MaxAttachments} вложений.",
                nameof(attachmentIds));
        }

        if (normalizedAttachmentIds.Any(attachmentId => attachmentId == Guid.Empty))
        {
            throw new ArgumentException("Идентификатор вложения не может быть пустым.", nameof(attachmentIds));
        }

        if (normalizedAttachmentIds.Distinct().Count() != normalizedAttachmentIds.Length)
        {
            throw new ArgumentException("Идентификаторы вложений не должны повторяться.", nameof(attachmentIds));
        }

        var completion = new WorkCompletion
        {
            Id = Guid.CreateVersion7(),
            WorkOrderId = workOrderId,
            SubmittedBy = submittedBy,
            LeadWorkerId = leadWorkerId,
            Note = normalizedNote,
            Status = WorkCompletionStatus.Submitted,
            SubmittedAt = submittedAt,
        };

        foreach (var attachmentId in normalizedAttachmentIds)
        {
            completion._attachments.Add(
                WorkCompletionAttachment.Create(completion.Id, attachmentId));
        }

        return completion;
    }

    /// <summary>
    /// Проверяет, совпадает ли отчёт с повторно отправленным запросом.
    /// </summary>
    /// <param name="submittedBy">Сотрудник, отправивший отчёт.</param>
    /// <param name="leadWorkerId">Главный/бригадир.</param>
    /// <param name="note">Комментарий.</param>
    /// <param name="attachmentIds">Идентификаторы вложений.</param>
    /// <returns><c>true</c>, если запрос повторяет этот отчёт.</returns>
    public bool MatchesSubmission(
        Guid submittedBy,
        Guid? leadWorkerId,
        string? note,
        IReadOnlyCollection<Guid> attachmentIds)
    {
        if (SubmittedBy != submittedBy || LeadWorkerId != leadWorkerId)
        {
            return false;
        }

        if (!string.Equals(Note, NormalizeNote(note), StringComparison.Ordinal))
        {
            return false;
        }

        var normalizedAttachmentIds = attachmentIds
            .OrderBy(attachmentId => attachmentId)
            .ToArray();

        return AttachmentIds.SequenceEqual(normalizedAttachmentIds);
    }

    /// <summary>Принимает отчёт диспетчером.</summary>
    /// <param name="reviewedBy">Проверивший сотрудник.</param>
    /// <param name="reviewedAt">Момент проверки.</param>
    public void Accept(Guid reviewedBy, DateTimeOffset reviewedAt)
    {
        EnsureSubmitted();

        Status = WorkCompletionStatus.Accepted;
        ReviewedBy = reviewedBy;
        ReviewedAt = reviewedAt;
        RejectionComment = null;
    }

    /// <summary>Отклоняет отчёт диспетчером.</summary>
    /// <param name="reviewedBy">Проверивший сотрудник.</param>
    /// <param name="comment">Причина отклонения.</param>
    /// <param name="reviewedAt">Момент проверки.</param>
    /// <exception cref="ArgumentException">Комментарий пустой.</exception>
    public void Reject(Guid reviewedBy, string comment, DateTimeOffset reviewedAt)
    {
        EnsureSubmitted();
        ArgumentException.ThrowIfNullOrWhiteSpace(comment);

        Status = WorkCompletionStatus.Rejected;
        ReviewedBy = reviewedBy;
        ReviewedAt = reviewedAt;
        RejectionComment = comment.Trim();
    }

    private static string? NormalizeNote(string? note)
    {
        if (string.IsNullOrWhiteSpace(note))
        {
            return null;
        }

        var normalized = note.Trim();
        if (normalized.Length > MaxNoteLength)
        {
            throw new ArgumentException(
                $"Комментарий к отчёту не должен превышать {MaxNoteLength} символов.",
                nameof(note));
        }

        return normalized;
    }

    private void EnsureSubmitted()
    {
        if (Status != WorkCompletionStatus.Submitted)
        {
            throw new InvalidOperationException(
                $"Проверить отчёт в состоянии {Status} нельзя.");
        }
    }
}
