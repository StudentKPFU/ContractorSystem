using IncidentService.Application.Catalog;
using IncidentService.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace IncidentService.Infrastructure.Catalog;

/// <summary>
/// Проверка категории по локальной проекции.
/// </summary>
/// <param name="dbContext">Контекст базы Incident.</param>
public sealed class CategoryCatalog(IncidentDbContext dbContext) : ICategoryCatalog
{
    /// <inheritdoc />
    public Task<bool> IsActiveAsync(string code, CancellationToken cancellationToken)
        => dbContext.CategoryProjections
            .AsNoTracking()
            .AnyAsync(category => category.Code == code && category.IsActive, cancellationToken);

    /// <inheritdoc />
    public async Task<IReadOnlyList<CategoryOption>> GetActiveAsync(CancellationToken cancellationToken)
        => await dbContext.CategoryProjections
            .AsNoTracking()
            .Where(category => category.IsActive)
            .OrderBy(category => category.Code)
            .Select(category => new CategoryOption(category.Code, category.Name))
            .ToListAsync(cancellationToken);
}
