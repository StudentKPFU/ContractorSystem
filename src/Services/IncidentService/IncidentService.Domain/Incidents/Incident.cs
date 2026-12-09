using IncidentService.Domain.Reports;

namespace IncidentService.Domain.Incidents;

/// <summary>
/// Зарегистрированный инцидент.
/// </summary>
/// <remarks>
/// Создаётся только из обращения методом <see cref="Register"/> и в статусе
/// <see cref="IncidentStatus.Registered"/>. О нарядах инцидент не знает: статусы приходят
/// событиями из Dispatch (ADR-006).
/// </remarks>
public sealed class Incident
{
    private Incident()
    {
        // Для EF Core: материализация сущности из БД.
    }

    /// <summary>Идентификатор инцидента.</summary>
    public Guid Id { get; private set; }

    /// <summary>Идентификатор обращения, из которого создан инцидент.</summary>
    public Guid ReportId { get; private set; }

    /// <summary>Код категории из справочника NSI.</summary>
    public string CategoryCode { get; private set; } = string.Empty;

    /// <summary>Объект инфраструктуры из NSI. В MVP не заполняется: объект определяет IoT, а не житель.</summary>
    public Guid? AssetId { get; private set; }

    /// <summary>Вид объекта, который выбрал житель: подсказка маршрутизатору, а не точная привязка.</summary>
    public string? AssetKindCode { get; private set; }

    /// <summary>Адрес текстом из обращения: справочно для исполнителя.</summary>
    public string? AddressText { get; private set; }

    /// <summary>Широта.</summary>
    public double Latitude { get; private set; }

    /// <summary>Долгота.</summary>
    public double Longitude { get; private set; }

    /// <summary>Состояние инцидента.</summary>
    public IncidentStatus Status { get; private set; }

    /// <summary>Помечает инцидент назначенным на наряд (событие из Dispatch).</summary>
    /// <param name="at">Момент назначения.</param>
    public void AssignToWorkOrder(DateTimeOffset at)
    {
        if (Status == IncidentStatus.Registered)
        {
            Status = IncidentStatus.Assigned;
        }

        UpdatedAt = at;
    }

    /// <summary>Момент последнего изменения записи.</summary>
    public DateTimeOffset UpdatedAt { get; private set; }

    /// <summary>Причина закрытия.</summary>
    public IncidentCloseReason? CloseReason { get; private set; }

    /// <summary>Момент регистрации.</summary>
    public DateTimeOffset RegisteredAt { get; private set; }

    /// <summary>Момент, когда результат работ проверен и принят.</summary>
    public DateTimeOffset? ResolvedAt { get; private set; }

    /// <summary>Момент закрытия.</summary>
    public DateTimeOffset? ClosedAt { get; private set; }

    /// <summary>
    /// Регистрирует инцидент по обращению: копирует категорию и координаты.
    /// </summary>
    /// <param name="report">Обращение, из которого создаётся инцидент.</param>
    /// <param name="now">Момент регистрации.</param>
    /// <returns>Новый инцидент в статусе <see cref="IncidentStatus.Registered"/>.</returns>
    public static Incident Register(Report report, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(report);

        return new Incident
        {
            Id = Guid.CreateVersion7(),
            ReportId = report.Id,
            CategoryCode = report.CategoryCode,

            // STUB-04: объект из NSI не определяется, маршрутизация по объекту — Этап 2 (N-11).
            AssetId = null,
            AssetKindCode = report.AssetKindCode,
            AddressText = report.AddressText,
            Latitude = report.Latitude,
            Longitude = report.Longitude,
            Status = IncidentStatus.Registered,
            RegisteredAt = now,
            UpdatedAt = now,
        };
    }
}
