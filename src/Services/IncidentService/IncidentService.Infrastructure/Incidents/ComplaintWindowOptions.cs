namespace IncidentService.Infrastructure.Incidents;

/// <summary>Настройки фонового автозакрытия окон подтверждения.</summary>
public sealed class ComplaintWindowOptions
{
    /// <summary>Имя секции конфигурации.</summary>
    public const string SectionName = "ComplaintWindow";

    /// <summary>Пауза между циклами сканирования.</summary>
    public TimeSpan PollInterval { get; set; } = TimeSpan.FromSeconds(30);

    /// <summary>Максимальное количество окон, закрываемых за одну транзакцию.</summary>
    public int BatchSize { get; set; } = 100;
}
