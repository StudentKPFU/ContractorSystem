namespace IncidentService.Domain.Incidents;

/// <summary>
/// Зарегистрированный инцидент.
/// </summary>
/// <remarks>
/// Создаётся из обращения в той же транзакции и в статусе <see cref="IncidentStatus.Registered"/>.
/// О нарядах инцидент не знает: статусы приходят событиями из Dispatch (ADR-006).
/// </remarks>
public sealed class Incident
{
    /// <summary>Идентификатор инцидента.</summary>
    public Guid Id { get; set; }

    /// <summary>Идентификатор обращения, из которого создан инцидент.</summary>
    public Guid ReportId { get; set; }

    /// <summary>Код категории из справочника NSI.</summary>
    public string CategoryCode { get; set; } = string.Empty;

    /// <summary>Объект инфраструктуры из NSI. В MVP не заполняется: маршрутизация по объекту — Этап 2.</summary>
    public Guid? AssetId { get; set; }

    /// <summary>Широта.</summary>
    public double Latitude { get; set; }

    /// <summary>Долгота.</summary>
    public double Longitude { get; set; }

    /// <summary>Состояние инцидента.</summary>
    public IncidentStatus Status { get; set; }

    /// <summary>Причина закрытия.</summary>
    public IncidentCloseReason? CloseReason { get; set; }

    /// <summary>Момент регистрации.</summary>
    public DateTimeOffset RegisteredAt { get; set; }

    /// <summary>Момент, когда результат работ проверен и принят.</summary>
    public DateTimeOffset? ResolvedAt { get; set; }

    /// <summary>Момент закрытия.</summary>
    public DateTimeOffset? ClosedAt { get; set; }
}
