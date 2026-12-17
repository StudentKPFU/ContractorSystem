using DispatchService.Application.Persistence;
using Microsoft.EntityFrameworkCore;

namespace DispatchService.Application.WorkOrders;

/// <summary>
/// Читает карточку наряда с проверкой принадлежности организации.
/// </summary>
/// <param name="dbContext">Доступ прикладного слоя к данным Dispatch.</param>
public sealed class GetWorkOrderHandler(IDispatchDbContext dbContext) : IWorkOrderQuery
{
    /// <inheritdoc />
    public async Task<WorkOrderView> GetAsync(
        Guid workOrderId,
        Guid organizationId,
        CancellationToken cancellationToken)
    {
        var workOrder = await dbContext.WorkOrders
            .AsNoTracking()
            .Include(item => item.SlaIntervals)
            .Include(item => item.Assignments)
             .ThenInclude(assignment => assignment.Workers)
            .Include(item => item.Completions)
             .ThenInclude(completion => completion.Attachments)
            .SingleOrDefaultAsync(item => item.Id == workOrderId, cancellationToken)
            ?? throw new WorkOrderNotFoundException(workOrderId);

        if (workOrder.ContractorId != organizationId)
        {
            throw new WorkOrderAccessDeniedException(workOrderId);
        }

        return WorkOrderViewMapper.Map(workOrder);
    }
}
