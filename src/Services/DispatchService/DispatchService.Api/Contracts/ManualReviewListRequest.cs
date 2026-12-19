namespace DispatchService.Api.Contracts;

/// <summary>Параметры очереди ручных разборов.</summary>
public sealed class ManualReviewListRequest
{
    /// <summary>Состояние разбора; по умолчанию Open.</summary>
    public string? Status { get; init; }

    /// <summary>Вид разбора.</summary>
    public string? Kind { get; init; }

    /// <summary>Номер страницы с 1.</summary>
    public int? Page { get; init; }

    /// <summary>Размер страницы от 1 до 100.</summary>
    public int? PageSize { get; init; }
}

/// <summary>Тело команды решения по ручному разбору.</summary>
public sealed class DecideManualReviewRequest
{
    /// <summary>Выбранное решение.</summary>
    public string? Decision { get; init; }

    /// <summary>Обоснование решения.</summary>
    public string? Reason { get; init; }

    /// <summary>Новая организация при переназначении.</summary>
    public Guid? NewContractorId { get; init; }
}
