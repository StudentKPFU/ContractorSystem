using System.Collections.Concurrent;

namespace NotifyService.Application.Notifications;

/// <summary>
/// Лёгкий справочник связей, накопленных из потока событий: инцидент → житель,
/// наряд → организация и исполнители. Нужен только для адресации SignalR-сигналов.
/// </summary>
public sealed class NotificationDirectory
{
    private readonly ConcurrentDictionary<Guid, Guid> _incidentResidents = new();
    private readonly ConcurrentDictionary<Guid, Guid> _workOrderContractors = new();
    private readonly ConcurrentDictionary<Guid, Guid> _workOrderResidents = new();
    private readonly ConcurrentDictionary<Guid, IReadOnlyList<Guid>> _workOrderWorkers = new();

    /// <summary>Запоминает жителя, создавшего инцидент.</summary>
    /// <param name="incidentId">Инцидент.</param>
    /// <param name="residentId">Житель.</param>
    public void RememberIncidentResident(Guid incidentId, Guid residentId)
    {
        if (incidentId != Guid.Empty && residentId != Guid.Empty)
        {
            _incidentResidents[incidentId] = residentId;
        }
    }

    /// <summary>Возвращает жителя инцидента, если он известен.</summary>
    /// <param name="incidentId">Инцидент.</param>
    /// <returns>Идентификатор жителя или <c>null</c>.</returns>
    public Guid? FindIncidentResident(Guid incidentId)
        => _incidentResidents.TryGetValue(incidentId, out var residentId) ? residentId : null;

    /// <summary>Запоминает организацию и жителя наряда.</summary>
    /// <param name="workOrderId">Наряд.</param>
    /// <param name="contractorId">Организация.</param>
    /// <param name="incidentId">Основной инцидент наряда.</param>
    public void RememberWorkOrder(Guid workOrderId, Guid contractorId, Guid? incidentId = null)
    {
        if (workOrderId == Guid.Empty)
        {
            return;
        }

        if (contractorId != Guid.Empty)
        {
            _workOrderContractors[workOrderId] = contractorId;
        }

        if (incidentId is { } id
            && _incidentResidents.TryGetValue(id, out var residentId))
        {
            _workOrderResidents[workOrderId] = residentId;
        }
    }

    /// <summary>Запоминает исполнителей наряда.</summary>
    /// <param name="workOrderId">Наряд.</param>
    /// <param name="workerIds">Назначенные исполнители.</param>
    public void RememberWorkers(Guid workOrderId, IReadOnlyList<Guid> workerIds)
    {
        if (workOrderId != Guid.Empty && workerIds.Count > 0)
        {
            _workOrderWorkers[workOrderId] = [.. workerIds.Where(id => id != Guid.Empty).Distinct()];
        }
    }

    /// <summary>Возвращает организацию наряда, если она известна.</summary>
    /// <param name="workOrderId">Наряд.</param>
    /// <returns>Идентификатор организации или <c>null</c>.</returns>
    public Guid? FindWorkOrderContractor(Guid workOrderId)
        => _workOrderContractors.TryGetValue(workOrderId, out var contractorId) ? contractorId : null;

    /// <summary>Возвращает жителя наряда, если он известен.</summary>
    /// <param name="workOrderId">Наряд.</param>
    /// <returns>Идентификатор жителя или <c>null</c>.</returns>
    public Guid? FindWorkOrderResident(Guid workOrderId)
        => _workOrderResidents.TryGetValue(workOrderId, out var residentId) ? residentId : null;

    /// <summary>Возвращает исполнителей наряда, если они известны.</summary>
    /// <param name="workOrderId">Наряд.</param>
    /// <returns>Список исполнителей.</returns>
    public IReadOnlyList<Guid> FindWorkOrderWorkers(Guid workOrderId)
        => _workOrderWorkers.TryGetValue(workOrderId, out var workers) ? workers : [];
}
