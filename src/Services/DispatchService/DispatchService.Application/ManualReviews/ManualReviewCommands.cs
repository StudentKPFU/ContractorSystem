using DispatchService.Domain.Reviews;
using MediatR;

namespace DispatchService.Application.ManualReviews;

/// <summary>Команда принятия решения мэрии по ручному разбору.</summary>
/// <param name="ManualReviewId">Идентификатор разбора.</param>
/// <param name="Decision">Выбранное решение.</param>
/// <param name="Reason">Обоснование решения.</param>
/// <param name="NewContractorId">Новая организация при переназначении.</param>
/// <param name="ActorId">Администратор, принявший решение.</param>
/// <param name="CorrelationId">Идентификатор корреляции запроса.</param>
public sealed record DecideManualReviewCommand(
    Guid ManualReviewId,
    ManualReviewDecision Decision,
    string Reason,
    Guid? NewContractorId,
    Guid ActorId,
    Guid CorrelationId) : IRequest<ManualReviewDecisionResult>;

/// <summary>Компактный результат решения по ручному разбору.</summary>
/// <param name="ManualReviewId">Идентификатор разбора.</param>
/// <param name="Status">Новое состояние разбора.</param>
/// <param name="Decision">Принятое решение.</param>
/// <param name="ResultWorkOrderId">Наряд для продолжения работы.</param>
/// <param name="DecidedAt">Момент решения.</param>
public sealed record ManualReviewDecisionResult(
    Guid ManualReviewId,
    string Status,
    string Decision,
    Guid? ResultWorkOrderId,
    DateTimeOffset DecidedAt);
