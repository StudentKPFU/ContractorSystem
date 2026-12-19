using System.Text.Json.Serialization;

namespace ContractorSystem.Web.Services;

/// <summary>Запрос на создание сессии загрузки файла.</summary>
public sealed record CreateUploadRequest(
    [property: JsonPropertyName("kind")] string Kind,
    [property: JsonPropertyName("contentType")] string ContentType,
    [property: JsonPropertyName("sizeBytes")] long SizeBytes);

/// <summary>Результат создания сессии загрузки: куда и с какими полями отправлять файл.</summary>
public sealed record CreateUploadResult(
    [property: JsonPropertyName("uploadSessionId")] Guid UploadSessionId,
    [property: JsonPropertyName("upload")] UploadTarget Upload,
    [property: JsonPropertyName("expiresAt")] DateTimeOffset ExpiresAt,
    [property: JsonPropertyName("maxSizeBytes")] long MaxSizeBytes);

/// <summary>Адрес presigned POST-формы и подписанные поля.</summary>
public sealed record UploadTarget(
    [property: JsonPropertyName("url")] string Url,
    [property: JsonPropertyName("fields")] IReadOnlyDictionary<string, string> Fields);

/// <summary>Результат подтверждения загрузки.</summary>
public sealed record ConfirmUploadResult(
    [property: JsonPropertyName("attachmentId")] Guid AttachmentId,
    [property: JsonPropertyName("status")] string Status,
    [property: JsonPropertyName("contentType")] string ContentType,
    [property: JsonPropertyName("sizeBytes")] long SizeBytes,
    [property: JsonPropertyName("checksumSha256")] string ChecksumSha256,
    [property: JsonPropertyName("uploadedAt")] DateTimeOffset UploadedAt);

/// <summary>Временная ссылка на просмотр вложения.</summary>
public sealed record AttachmentUrlResult(
    [property: JsonPropertyName("attachmentId")] Guid AttachmentId,
    [property: JsonPropertyName("url")] string Url,
    [property: JsonPropertyName("expiresAt")] DateTimeOffset ExpiresAt);
