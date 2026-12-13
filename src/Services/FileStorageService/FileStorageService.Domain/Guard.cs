namespace FileStorageService.Domain;

/// <summary>
/// Проверки, общие для доменной модели вложений.
/// </summary>
/// <remarks>
/// Вложения приходят из внешнего мира (заголовки, клиентские имена файлов), поэтому пустые
/// и слишком длинные значения отсекаются в момент создания сущности, а не при сохранении.
/// </remarks>
internal static class Guard
{
    /// <summary>Проверяет, что строка не пустая, обрезает пробелы и ограничивает длину.</summary>
    /// <param name="value">Проверяемое значение.</param>
    /// <param name="paramName">Имя параметра для сообщения об ошибке.</param>
    /// <param name="maxLength">Максимальная длина, согласованная с колонкой в базе.</param>
    /// <returns>Обрезанное значение.</returns>
    public static string NotEmpty(string value, string paramName, int maxLength)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value, paramName);

        var trimmed = value.Trim();

        if (trimmed.Length > maxLength)
        {
            throw new ArgumentException($"Значение длиннее {maxLength} символов.", paramName);
        }

        return trimmed;
    }

    /// <summary>Проверяет, что строка не пустая, обрезает пробелы и ограничивает длину, если значение задано.</summary>
    /// <param name="value">Проверяемое значение или <c>null</c>.</param>
    /// <param name="paramName">Имя параметра для сообщения об ошибке.</param>
    /// <param name="maxLength">Максимальная длина, согласованная с колонкой в базе.</param>
    /// <returns>Обрезанное значение или <c>null</c>.</returns>
    public static string? Optional(string? value, string paramName, int maxLength)
        => string.IsNullOrWhiteSpace(value) ? null : NotEmpty(value, paramName, maxLength);

    /// <summary>Проверяет, что идентификатор задан.</summary>
    /// <param name="value">Проверяемый идентификатор.</param>
    /// <param name="paramName">Имя параметра для сообщения об ошибке.</param>
    /// <returns>Тот же идентификатор.</returns>
    public static Guid NotEmpty(Guid value, string paramName)
        => value == Guid.Empty ? throw new ArgumentException("Идентификатор обязателен.", paramName) : value;

    /// <summary>Проверяет, что число положительное.</summary>
    /// <param name="value">Проверяемое число.</param>
    /// <param name="paramName">Имя параметра для сообщения об ошибке.</param>
    /// <returns>То же число.</returns>
    public static long Positive(long value, string paramName)
        => value > 0 ? value : throw new ArgumentOutOfRangeException(paramName, value, "Значение должно быть положительным.");

    /// <summary>Проверяет, что контрольная сумма — SHA-256 в hex.</summary>
    /// <param name="value">Проверяемая сумма.</param>
    /// <param name="paramName">Имя параметра для сообщения об ошибке.</param>
    /// <returns>Сумма в нижнем регистре.</returns>
    public static string Sha256(string value, string paramName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value, paramName);

        var normalized = value.Trim();

        if (normalized.Length != 64 || !normalized.All(Uri.IsHexDigit))
        {
            throw new ArgumentException("Контрольная сумма должна быть SHA-256 в hex (64 символа).", paramName);
        }

        return normalized.ToLowerInvariant();
    }
}
