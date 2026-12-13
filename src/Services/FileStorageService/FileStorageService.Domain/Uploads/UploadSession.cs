using FileStorageService.Domain.Attachments;

namespace FileStorageService.Domain.Uploads;

/// <summary>
/// Сессия загрузки: разрешение на одну загрузку в объектное хранилище по временной ссылке.
/// </summary>
/// <remarks>
/// Сервис выдаёт presigned URL и запоминает, что и куда клиент собирается загрузить. Подтверждение
/// загрузки превращает сессию во вложение; до подтверждения файла в базе нет — есть только сессия.
/// Срок действия ссылки ограничен, чтобы выданное разрешение не жило бесконечно.
/// </remarks>
public sealed class UploadSession
{
    private UploadSession()
    {
    }

    private UploadSession(
        Guid id,
        Guid ownerId,
        string? ownerTenantId,
        AttachmentKind intendedKind,
        string declaredContentType,
        long declaredSizeBytes,
        string objectKey,
        UploadSessionStatus status,
        DateTimeOffset issuedAt,
        DateTimeOffset expiresAt,
        DateTimeOffset? completedAt)
    {
        Id = id;
        OwnerId = ownerId;
        OwnerTenantId = ownerTenantId;
        IntendedKind = intendedKind;
        DeclaredContentType = declaredContentType;
        DeclaredSizeBytes = declaredSizeBytes;
        ObjectKey = objectKey;
        Status = status;
        IssuedAt = issuedAt;
        ExpiresAt = expiresAt;
        CompletedAt = completedAt;
    }

    /// <summary>Идентификатор сессии; он же станет идентификатором вложения.</summary>
    public Guid Id { get; private set; }

    /// <summary>Владелец будущего файла.</summary>
    public Guid OwnerId { get; private set; }

    /// <summary>Город или организация владельца; в MVP не заполняется.</summary>
    public string? OwnerTenantId { get; private set; }

    /// <summary>Заявленное назначение вложения.</summary>
    public AttachmentKind IntendedKind { get; private set; }

    /// <summary>Заявленный MIME-тип.</summary>
    public string DeclaredContentType { get; private set; } = string.Empty;

    /// <summary>Заявленный размер в байтах.</summary>
    public long DeclaredSizeBytes { get; private set; }

    /// <summary>Ключ объекта, который будет создан при загрузке.</summary>
    public string ObjectKey { get; private set; } = string.Empty;

    /// <summary>Состояние сессии.</summary>
    public UploadSessionStatus Status { get; private set; }

    /// <summary>Момент выдачи ссылки.</summary>
    public DateTimeOffset IssuedAt { get; private set; }

    /// <summary>Момент истечения ссылки.</summary>
    public DateTimeOffset ExpiresAt { get; private set; }

    /// <summary>Момент подтверждения загрузки.</summary>
    public DateTimeOffset? CompletedAt { get; private set; }

    /// <summary>
    /// Создаёт сессию загрузки на срок <paramref name="lifetime"/>.
    /// </summary>
    /// <param name="id">Идентификатор сессии.</param>
    /// <param name="ownerId">Владелец будущего файла.</param>
    /// <param name="ownerTenantId">Город или организация владельца; необязателен.</param>
    /// <param name="intendedKind">Назначение вложения.</param>
    /// <param name="declaredContentType">Заявленный MIME-тип.</param>
    /// <param name="declaredSizeBytes">Заявленный размер в байтах.</param>
    /// <param name="objectKey">Ключ объекта в хранилище.</param>
    /// <param name="issuedAt">Момент выдачи.</param>
    /// <param name="lifetime">Срок действия ссылки.</param>
    /// <returns>Новая сессия в статусе <see cref="UploadSessionStatus.Issued"/>.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Срок не положительный.</exception>
    /// <exception cref="ArgumentException">Нарушен инвариант сессии.</exception>
    public static UploadSession Create(
        Guid id,
        Guid ownerId,
        string? ownerTenantId,
        AttachmentKind intendedKind,
        string declaredContentType,
        long declaredSizeBytes,
        string objectKey,
        DateTimeOffset issuedAt,
        TimeSpan lifetime)
    {
        if (lifetime <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(lifetime), lifetime, "Срок действия ссылки должен быть положительным.");
        }

        return new UploadSession(
            Guard.NotEmpty(id, nameof(id)),
            Guard.NotEmpty(ownerId, nameof(ownerId)),
            Guard.Optional(ownerTenantId, nameof(ownerTenantId), 64),
            intendedKind,
            Guard.NotEmpty(declaredContentType, nameof(declaredContentType), 128),
            Guard.Positive(declaredSizeBytes, nameof(declaredSizeBytes)),
            Guard.NotEmpty(objectKey, nameof(objectKey), 512),
            UploadSessionStatus.Issued,
            issuedAt,
            issuedAt + lifetime,
            completedAt: null);
    }

    /// <summary>Истекла ли ссылка на момент <paramref name="now"/>.</summary>
    /// <param name="now">Текущий момент.</param>
    /// <returns><c>true</c>, если срок действия ссылки прошёл.</returns>
    public bool IsExpired(DateTimeOffset now) => now >= ExpiresAt;

    /// <summary>Можно ли ещё подтвердить загрузку по этой сессии.</summary>
    /// <param name="now">Текущий момент.</param>
    /// <returns><c>true</c>, если сессия выдана и срок не истёк.</returns>
    public bool IsActive(DateTimeOffset now) => Status == UploadSessionStatus.Issued && !IsExpired(now);

    /// <summary>Отмечает загрузку подтверждённой.</summary>
    /// <param name="now">Момент подтверждения.</param>
    /// <exception cref="InvalidOperationException">Сессия не активна или её срок истёк.</exception>
    public void MarkUploaded(DateTimeOffset now)
    {
        if (Status != UploadSessionStatus.Issued)
        {
            throw new InvalidOperationException("Подтвердить можно только выданную сессию загрузки.");
        }

        if (IsExpired(now))
        {
            throw new InvalidOperationException("Срок действия сессии загрузки истёк.");
        }

        Status = UploadSessionStatus.Uploaded;
        CompletedAt = now;
    }

    /// <summary>Помечает сессию истёкшей.</summary>
    /// <param name="now">Момент обнаружения истечения.</param>
    /// <exception cref="InvalidOperationException">Сессия уже не в состоянии «выдана».</exception>
    public void MarkExpired(DateTimeOffset now)
    {
        if (Status != UploadSessionStatus.Issued)
        {
            throw new InvalidOperationException("Истёкшей можно пометить только выданную сессию.");
        }

        if (!IsExpired(now))
        {
            throw new InvalidOperationException("Срок действия сессии ещё не истёк.");
        }

        Status = UploadSessionStatus.Expired;
    }
}
