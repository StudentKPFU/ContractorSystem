namespace FileStorageService.Domain.Attachments;

/// <summary>Состояние вложения.</summary>
public enum AttachmentStatus
{
    /// <summary>Загрузка начата, но объект ещё не подтверждён.</summary>
    Pending,

    /// <summary>Объект есть в хранилище, метаданные проверены.</summary>
    Available,

    /// <summary>Загрузка отклонена: размер, тип или содержимое не подошли.</summary>
    Rejected,

    /// <summary>Вложение удалено.</summary>
    Deleted,
}
