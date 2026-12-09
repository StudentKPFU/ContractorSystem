using System.Text.Json.Serialization;

namespace Contracts.Events.Attachment;

/// <summary>
/// Тело события <c>AttachmentUploaded</c> v1: файл загружен и подтверждён.
/// </summary>
/// <remarks>
/// Событие сигналит о появлении доступного вложения; <c>objectKey</c> намеренно не передаётся,
/// чтобы не раскрывать внутреннюю раскладку хранилища. Схема —
/// <c>contracts/attachment/attachment-uploaded.schema.json</c>.
/// </remarks>
public sealed record AttachmentUploadedV1 : IEventContract
{
    /// <inheritdoc />
    public static string EventType => EventTypeNames.AttachmentUploaded;

    /// <inheritdoc />
    public static int EventVersion => 1;

    /// <summary>Идентификатор вложения.</summary>
    [JsonPropertyName("attachmentId")]
    public required Guid AttachmentId { get; init; }

    /// <summary>Пользователь, загрузивший файл.</summary>
    [JsonPropertyName("ownerId")]
    public required Guid OwnerId { get; init; }

    /// <summary>Город или организация владельца; в MVP не заполняется.</summary>
    [JsonPropertyName("tenantId")]
    public Guid? TenantId { get; init; }

    /// <summary>MIME-тип, проверенный при подтверждении загрузки.</summary>
    [JsonPropertyName("contentType")]
    public required string ContentType { get; init; }

    /// <summary>Фактический размер файла в байтах.</summary>
    [JsonPropertyName("sizeBytes")]
    public required long SizeBytes { get; init; }

    /// <summary>Момент подтверждения загрузки.</summary>
    [JsonPropertyName("uploadedAt")]
    public required DateTimeOffset UploadedAt { get; init; }
}
