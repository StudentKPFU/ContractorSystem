namespace NSIService.Domain.Assets;

/// <summary>
/// Категория инцидента, которую обслуживает зона (если зона не покрывает все категории).
/// </summary>
public sealed class CoverageAreaCategory
{
    private CoverageAreaCategory()
    {
    }

    private CoverageAreaCategory(Guid coverageAreaId, string categoryCode)
    {
        CoverageAreaId = coverageAreaId;
        CategoryCode = categoryCode;
    }

    /// <summary>Зона обслуживания.</summary>
    public Guid CoverageAreaId { get; private set; }

    /// <summary>Код категории инцидента.</summary>
    public string CategoryCode { get; private set; } = string.Empty;

    /// <summary>Создаёт связь зоны с категорией.</summary>
    /// <param name="coverageAreaId">Зона обслуживания.</param>
    /// <param name="categoryCode">Код категории.</param>
    /// <returns>Новая связь.</returns>
    public static CoverageAreaCategory Create(Guid coverageAreaId, string categoryCode)
        => new(
            Guard.NotEmpty(coverageAreaId, nameof(coverageAreaId)),
            Guard.NotEmpty(categoryCode, nameof(categoryCode), 64));
}
