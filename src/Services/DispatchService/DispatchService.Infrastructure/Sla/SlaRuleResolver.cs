using DispatchService.Application.Sla;
using DispatchService.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace DispatchService.Infrastructure.Sla;

/// <summary>
/// Подбирает норматив SLA по локальным проекциям категорий и нормативов NSI.
/// </summary>
/// <param name="dbContext">Контекст базы Dispatch.</param>
public sealed class SlaRuleResolver(DispatchDbContext dbContext) : ISlaRuleResolver
{
    /// <inheritdoc />
    public async Task<SlaRuleResolution> ResolveAsync(
        string categoryCode,
        string cityCode,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(categoryCode))
        {
            return SlaRuleResolution.Unresolved("Не задана категория инцидента.");
        }

        if (string.IsNullOrWhiteSpace(cityCode))
        {
            return SlaRuleResolution.Unresolved("Не задан город объекта.");
        }

        var category = await dbContext.CategoryProjections
            .AsNoTracking()
            .SingleOrDefaultAsync(item => item.Code == categoryCode, cancellationToken);

        if (category is null)
        {
            return SlaRuleResolution.Unresolved(
                $"Категория '{categoryCode}' отсутствует в проекции NSI.");
        }

        if (!category.IsActive)
        {
            return SlaRuleResolution.Unresolved(
                $"Категория '{categoryCode}' неактивна в проекции NSI.");
        }

        if (string.IsNullOrWhiteSpace(category.DefaultPriority))
        {
            return SlaRuleResolution.Unresolved(
                $"Для категории '{categoryCode}' не задан приоритет по умолчанию.");
        }

        var rules = await dbContext.SlaRuleProjections
            .AsNoTracking()
            .Where(rule =>
                rule.IsActive
                && rule.CityCode == cityCode
                && rule.CategoryCode == categoryCode
                && rule.Priority == category.DefaultPriority)
            .ToListAsync(cancellationToken);

        if (rules.Count == 0)
        {
            return SlaRuleResolution.Unresolved(
                $"Нет активного норматива SLA для категории '{categoryCode}', города '{cityCode}' и приоритета '{category.DefaultPriority}'.");
        }

        if (rules.Count > 1)
        {
            return SlaRuleResolution.Unresolved(
                $"Найдено несколько активных нормативов SLA для категории '{categoryCode}', города '{cityCode}' и приоритета '{category.DefaultPriority}'.");
        }

        var rule = rules[0];

        return SlaRuleResolution.Resolved(
            rule.Id,
            rule.Priority,
            rule.ReactionMinutes,
            rule.ResolutionMinutes);
    }
}
