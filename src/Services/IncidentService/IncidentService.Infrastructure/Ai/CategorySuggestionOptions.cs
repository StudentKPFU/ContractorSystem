namespace IncidentService.Infrastructure.Ai;

/// <summary>Настройки необязательной AI-подсказки категории обращения.</summary>
public sealed class CategorySuggestionOptions
{
    /// <summary>Имя секции конфигурации.</summary>
    public const string SectionName = "CategorySuggestion";

    /// <summary>Включает обращение к внешней модели. По умолчанию выключено.</summary>
    public bool Enabled { get; set; }

    /// <summary>Базовый адрес OpenAI-совместимого API DeepSeek.</summary>
    public string BaseUrl { get; set; } = "https://api.deepseek.com/";

    /// <summary>Имя модели DeepSeek.</summary>
    public string Model { get; set; } = "deepseek-flash";

    /// <summary>Секретный API-ключ; задаётся окружением или user-secrets, не appsettings.</summary>
    public string? ApiKey { get; set; }

    /// <summary>Максимальное время ожидания ответа модели.</summary>
    public TimeSpan Timeout { get; set; } = TimeSpan.FromSeconds(15);

    /// <summary>Максимум запросов подсказки на одного жителя в минуту.</summary>
    public int MaxRequestsPerMinute { get; set; } = 5;
}
