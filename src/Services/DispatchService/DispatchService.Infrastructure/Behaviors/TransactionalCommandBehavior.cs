using DispatchService.Application.WorkOrders;
using DispatchService.Infrastructure.Persistence;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace DispatchService.Infrastructure.Behaviors;

/// <summary>
/// Сохраняет изменения HTTP-команды и обрабатывает конфликт оптимистической конкурентности.
/// </summary>
/// <remarks>
/// Применяется только к запросам, помеченным <see cref="ICommand{TResponse}"/>. Event-хэндлеры
/// Kafka не проходят через MediatR: транзакцией там владеет потребитель. После конфликта
/// change tracker очищается, а команда выполняется повторно: Application-хэндлер заново читает
/// актуальное состояние и решает, вернуть идемпотентный результат или конфликт.
/// </remarks>
/// <typeparam name="TRequest">Запрос MediatR.</typeparam>
/// <typeparam name="TResponse">Результат запроса.</typeparam>
/// <param name="dbContext">Контекст базы Dispatch.</param>
public sealed class TransactionalCommandBehavior<TRequest, TResponse>(
    DispatchDbContext dbContext) : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull
{
    private const int MaxAttempts = 2;

    /// <inheritdoc />
    public async Task<TResponse> Handle(
        TRequest request,
        RequestHandlerDelegate<TResponse> next,
        CancellationToken cancellationToken)
    {
        if (request is not ICommand<TResponse>)
        {
            return await next(cancellationToken);
        }

        for (var attempt = 0; attempt < MaxAttempts; attempt++)
        {
            try
            {
                var response = await next(cancellationToken);

                await dbContext.SaveChangesAsync(cancellationToken);

                return response;
            }
            catch (DbUpdateConcurrencyException) when (attempt < MaxAttempts - 1)
            {
                dbContext.ChangeTracker.Clear();
            }
            catch (DbUpdateConcurrencyException exception)
            {
                dbContext.ChangeTracker.Clear();

                throw new WorkOrderStateConflictException(
                    $"Состояние наряда изменилось: {exception.Message}");
            }
        }

        throw new WorkOrderStateConflictException("Не удалось сохранить изменения после конфликта конкурентности.");
    }
}
