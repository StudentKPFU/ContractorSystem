namespace FileStorageService.Domain.Attachments;

/// <summary>
/// Метаданные вложения: файл лежит в объектном хранилище, здесь — всё, что нужно для проверки прав
/// и выдачи ссылок.
/// </summary>
/// <remarks>
/// Байты файла в базе не хранятся (ADR-002): в PostgreSQL только метаданные и состояние, сам объект —
/// в MinIO. Статус <see cref="AttachmentStatus.Available"/> выставляется только после подтверждения
/// загрузки, когда сервис убедился, что объект существует, его размер и тип совпадают с заявленными.
/// </remarks>
public sealed class Attachment
{
    private Attachment()
    {
    }

    private Attachment(
        Guid id,
        Guid ownerId,
        string? ownerTenantId,
        AttachmentKind kind,
        string bucket,
        string objectKey,
        string contentType,
        long sizeBytes,
        string checksumSha256,
        AttachmentStatus status,
        DateTimeOffset createdAt,
        DateTimeOffset? expiresAt)
    {
        Id = id;
        OwnerId = ownerId;
        OwnerTenantId = ownerTenantId;
        Kind = kind;
        Bucket = bucket;
        ObjectKey = objectKey;
        ContentType = contentType;
        SizeBytes = sizeBytes;
        ChecksumSha256 = checksumSha256;
        Status = status;
        CreatedAt = createdAt;
        ExpiresAt = expiresAt;
    }

    /// <summary>Идентификатор вложения; совпадает с идентификатором сессии загрузки.</summary>
    public Guid Id { get; private set; }

    /// <summary>Пользователь, загрузивший файл.</summary>
    public Guid OwnerId { get; private set; }

    /// <summary>Город или организация владельца; в MVP не заполняется.</summary>
    public string? OwnerTenantId { get; private set; }

    /// <summary>Назначение вложения.</summary>
    public AttachmentKind Kind { get; private set; }

    /// <summary>Бакет объектного хранилища.</summary>
    public string Bucket { get; private set; } = string.Empty;

    /// <summary>Ключ объекта в бакете.</summary>
    public string ObjectKey { get; private set; } = string.Empty;

    /// <summary>MIME-тип, проверенный по факту загрузки.</summary>
    public string ContentType { get; private set; } = string.Empty;

    /// <summary>Фактический размер объекта в байтах.</summary>
    public long SizeBytes { get; private set; }

    /// <summary>SHA-256 содержимого объекта в нижнем регистре hex.</summary>
    public string ChecksumSha256 { get; private set; } = string.Empty;

    /// <summary>Состояние вложения.</summary>
    public AttachmentStatus Status { get; private set; }

    /// <summary>Инцидент или наряд, к которому привязано вложение; в MVP не заполняется.</summary>
    public Guid? BoundEntityId { get; private set; }

    /// <summary>Тип сущности привязки: <c>Incident</c>, <c>WorkOrder</c>, <c>Completion</c>.</summary>
    public string? BoundEntityType { get; private set; }

    /// <summary>Клиент подтвердил привязку к сущности.</summary>
    public bool IsConfirmedByClient { get; private set; }

    /// <summary>Момент подтверждения загрузки.</summary>
    public DateTimeOffset CreatedAt { get; private set; }

    /// <summary>Срок хранения неподтверждённого вложения; <c>null</c> — бессрочно.</summary>
    public DateTimeOffset? ExpiresAt { get; private set; }

    /// <summary>
    /// Создаёт подтверждённое вложение в статусе <see cref="AttachmentStatus.Available"/>.
    /// </summary>
    /// <param name="id">Идентификатор вложения (он же идентификатор сессии загрузки).</param>
    /// <param name="ownerId">Владелец файла.</param>
    /// <param name="ownerTenantId">Город или организация владельца; необязателен.</param>
    /// <param name="kind">Назначение вложения.</param>
    /// <param name="bucket">Бакет хранилища.</param>
    /// <param name="objectKey">Ключ объекта.</param>
    /// <param name="contentType">Проверенный MIME-тип.</param>
    /// <param name="sizeBytes">Фактический размер в байтах.</param>
    /// <param name="checksumSha256">SHA-256 содержимого в hex.</param>
    /// <param name="createdAt">Момент подтверждения загрузки.</param>
    /// <param name="expiresAt">Срок хранения; <c>null</c> — бессрочно.</param>
    /// <returns>Новое доступное вложение.</returns>
    /// <exception cref="ArgumentException">Нарушен инвариант вложения.</exception>
    public static Attachment CreateAvailable(
        Guid id,
        Guid ownerId,
        string? ownerTenantId,
        AttachmentKind kind,
        string bucket,
        string objectKey,
        string contentType,
        long sizeBytes,
        string checksumSha256,
        DateTimeOffset createdAt,
        DateTimeOffset? expiresAt = null)
    {
        if (expiresAt is { } expires && expires <= createdAt)
        {
            throw new ArgumentOutOfRangeException(nameof(expiresAt), expires, "Срок хранения должен быть позже создания.");
        }

        return new Attachment(
            Guard.NotEmpty(id, nameof(id)),
            Guard.NotEmpty(ownerId, nameof(ownerId)),
            Guard.Optional(ownerTenantId, nameof(ownerTenantId), 64),
            kind,
            Guard.NotEmpty(bucket, nameof(bucket), 64),
            Guard.NotEmpty(objectKey, nameof(objectKey), 512),
            Guard.NotEmpty(contentType, nameof(contentType), 128),
            Guard.Positive(sizeBytes, nameof(sizeBytes)),
            Guard.Sha256(checksumSha256, nameof(checksumSha256)),
            AttachmentStatus.Available,
            createdAt,
            expiresAt);
    }

    /// <summary>Отклоняет вложение: загрузка не прошла проверку.</summary>
    /// <exception cref="InvalidOperationException">Вложение уже удалено.</exception>
    public void Reject()
    {
        if (Status == AttachmentStatus.Deleted)
        {
            throw new InvalidOperationException("Удалённое вложение нельзя отклонить.");
        }

        Status = AttachmentStatus.Rejected;
    }

    /// <summary>Помечает вложение удалённым.</summary>
    /// <exception cref="InvalidOperationException">Вложение уже удалено.</exception>
    public void MarkDeleted()
    {
        if (Status == AttachmentStatus.Deleted)
        {
            throw new InvalidOperationException("Вложение уже удалено.");
        }

        Status = AttachmentStatus.Deleted;
    }
}
