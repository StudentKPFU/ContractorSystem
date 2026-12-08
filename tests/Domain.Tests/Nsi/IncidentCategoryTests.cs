using NSIService.Domain.Catalog;
using Xunit;

namespace Domain.Tests.Nsi;

/// <summary>
/// Инварианты категории инцидента: окна дубликатов не могут быть нулевыми.
/// </summary>
public sealed class IncidentCategoryTests
{
    [Fact]
    public void Create_WithDefaults_UsesDuplicateWindowsFromAdr015()
    {
        var category = IncidentCategory.Create(Guid.CreateVersion7(), "WATER", "Водоснабжение");

        Assert.Equal(24, category.DuplicateWindowHours);
        Assert.Equal(50, category.DuplicateRadiusMeters);
        Assert.Equal(IncidentPriority.Normal, category.DefaultPriority);
        Assert.True(category.IsActive);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Create_WithNonPositiveWindow_Throws(int hours)
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            () => IncidentCategory.Create(Guid.CreateVersion7(), "WATER", "Водоснабжение", duplicateWindowHours: hours));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    public void Create_WithNonPositiveRadius_Throws(int meters)
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            () => IncidentCategory.Create(Guid.CreateVersion7(), "WATER", "Водоснабжение", duplicateRadiusMeters: meters));
    }

    [Fact]
    public void Create_WithEmptyCode_Throws()
    {
        Assert.ThrowsAny<ArgumentException>(() => IncidentCategory.Create(Guid.CreateVersion7(), "  ", "Водоснабжение"));
    }

    [Fact]
    public void Create_TrimsCodeAndName()
    {
        var category = IncidentCategory.Create(Guid.CreateVersion7(), "  WATER  ", "  Водоснабжение  ");

        Assert.Equal("WATER", category.Code);
        Assert.Equal("Водоснабжение", category.Name);
    }
}
