namespace FileStorageService.Domain.Uploads;

/// <summary>Состояние сессии загрузки.</summary>
public enum UploadSessionStatus
{
    /// <summary>Ссылка на загрузку выдана, объект ещё не подтверждён.</summary>
    Issued,

    /// <summary>Клиент подтвердил загрузку, объект проверен.</summary>
    Uploaded,

    /// <summary>Срок действия ссылки истёк.</summary>
    Expired,
}
