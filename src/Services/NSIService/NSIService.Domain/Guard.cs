namespace NSIService.Domain;

/// <summary>
/// Проверки, общие для доменной модели справочников.
/// </summary>
/// <remarks>
/// NSI — источник истины по кодам и наименованиям, поэтому пустые и слишком длинные значения
/// отсекаются в момент создания сущности, а не при сохранении в базу.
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
    public static int Positive(int value, string paramName)
        => value > 0 ? value : throw new ArgumentOutOfRangeException(paramName, value, "Значение должно быть положительным.");

    /// <summary>Проверяет, что число не отрицательное.</summary>
    /// <param name="value">Проверяемое число.</param>
    /// <param name="paramName">Имя параметра для сообщения об ошибке.</param>
    /// <returns>То же число.</returns>
    public static int NonNegative(int value, string paramName)
        => value >= 0 ? value : throw new ArgumentOutOfRangeException(paramName, value, "Значение не может быть отрицательным.");
}
