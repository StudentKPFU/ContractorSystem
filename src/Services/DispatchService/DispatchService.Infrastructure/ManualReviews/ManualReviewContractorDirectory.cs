using DispatchService.Application.ManualReviews;
using DispatchService.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace DispatchService.Infrastructure.ManualReviews;

/// <summary>Проверяет организацию для переназначения по проекциям NSI.</summary>
/// <param name="dbContext">Контекст базы Dispatch.</param>
public sealed class ManualReviewContractorDirectory(DispatchDbContext dbContext)
    : IManualReviewContractorDirectory
{
    /// <inheritdoc />
    public async Task<EligibleContractor?> FindEligibleAsync(
        Guid contractorId,
        CancellationToken cancellationToken = default)
    {
        return await (
                from candidate in dbContext.OrganizationProjections.AsNoTracking()
                join type in dbContext.OrganizationTypeProjections.AsNoTracking()
                    on candidate.OrganizationTypeCode equals type.Code
                where candidate.Id == contractorId
                      && candidate.Status == "Active"
                      && type.IsActive
                      && type.CanReceiveFromDispatch
                select new EligibleContractor(candidate.Id, candidate.CityCode))
            .SingleOrDefaultAsync(cancellationToken);
    }
}
