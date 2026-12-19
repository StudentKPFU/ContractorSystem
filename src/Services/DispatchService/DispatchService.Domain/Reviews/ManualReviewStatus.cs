namespace DispatchService.Domain.Reviews;

/// <summary>Состояние ручного разбора.</summary>
public enum ManualReviewStatus
{
    /// <summary>Ждёт решения мэрии.</summary>
    Open,

    /// <summary>Решение принято.</summary>
    Decided,
}
