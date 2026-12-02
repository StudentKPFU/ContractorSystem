using System.Text.Json;
using System.Text.Json.Serialization;

namespace Contracts.Events;

/// <summary>
/// Единые правила сериализации интеграционных событий.
/// </summary>
/// <remarks>
/// Настройки соответствуют <c>contracts/envelope.schema.json</c>:
/// имена полей в camelCase, необязательные поля пишутся как <c>null</c> (схема их допускает),
/// а лишние поля при чтении запрещены — как <c>additionalProperties: false</c> в схеме.
/// Даты пишутся в ISO 8601 через <see cref="DateTimeOffset"/>.
/// </remarks>
public static class EventSerializer
{
    /// <summary>Настройки сериализации событий. Только для чтения.</summary>
    public static JsonSerializerOptions Options { get; } = CreateOptions();

    /// <summary>Сериализует событие в JSON.</summary>
    public static string Serialize<T>(T value)
        => JsonSerializer.Serialize(value, Options);

    /// <summary>Сериализует событие в UTF-8 JSON — формат значения сообщения Kafka.</summary>
    public static byte[] SerializeToUtf8Bytes<T>(T value)
        => JsonSerializer.SerializeToUtf8Bytes(value, Options);

    /// <summary>Читает событие из JSON.</summary>
    /// <exception cref="JsonException">
    /// JSON не разбирается, не содержит обязательного поля конверта или содержит лишнее поле.
    /// </exception>
    public static T Deserialize<T>(string json)
        => JsonSerializer.Deserialize<T>(json, Options)
           ?? throw new JsonException($"Пустой JSON для типа {typeof(T).Name}.");

    /// <summary>Читает событие из UTF-8 JSON.</summary>
    /// <exception cref="JsonException">
    /// JSON не разбирается, не содержит обязательного поля конверта или содержит лишнее поле.
    /// </exception>
    public static T Deserialize<T>(ReadOnlySpan<byte> utf8Json)
        => JsonSerializer.Deserialize<T>(utf8Json, Options)
           ?? throw new JsonException($"Пустой JSON для типа {typeof(T).Name}.");

    private static JsonSerializerOptions CreateOptions()
    {
        var options = new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            DefaultIgnoreCondition = JsonIgnoreCondition.Never,
            UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
            WriteIndented = false,
        };

        options.MakeReadOnly();
        return options;
    }
}
