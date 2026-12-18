namespace DispatchService.Infrastructure.Sla;

/// <summary>Настройки фонового сканера нарушений SLA.</summary>
public sealed class SlaScannerOptions
{
    /// <summary>Имя секции конфигурации.</summary>
    public const string SectionName = "SlaScanner";

    /// <summary>Пауза между циклами сканирования.</summary>
    public TimeSpan PollInterval { get; set; } = TimeSpan.FromSeconds(30);
}
