namespace DispatchService.Domain.Reviews;

/// <summary>Причина открытия ручного разбора.</summary>
public enum ManualReviewKind
{
    /// <summary>Организация отклонила обычный наряд.</summary>
    ContractorRejected,

    /// <summary>Диспетчер не согласен с претензией жителя.</summary>
    ResidentDispute,

    /// <summary>Не удалось выполнить маршрутизацию или запустить SLA.</summary>
    Other,
}
