using NSIService.Domain.Cities;
using NSIService.Domain.Organizations;
using Xunit;

namespace Domain.Tests.Nsi;

/// <summary>
/// Инварианты организации: код и город обязательны, прекращение действия датируется.
/// </summary>
public sealed class OrganizationTests
{
    private static readonly DateTimeOffset Since = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Create_StartsActive()
    {
        var organization = CreateOrganization(inn: "5900000000");

        Assert.Equal(OrganizationStatus.Active, organization.Status);
        Assert.Equal("5900000000", organization.Inn);
        Assert.False(organization.IsIndependentCrew);
    }

    [Fact]
    public void Terminate_SetsStatusAndValidTo()
    {
        var organization = CreateOrganization();
        var terminatedAt = Since.AddYears(1);

        organization.Terminate(terminatedAt);

        Assert.Equal(OrganizationStatus.Terminated, organization.Status);
        Assert.Equal(terminatedAt, organization.ValidTo);
    }

    [Fact]
    public void Terminate_BeforeStart_Throws()
    {
        var organization = CreateOrganization();

        Assert.Throws<ArgumentOutOfRangeException>(() => organization.Terminate(Since.AddDays(-1)));
    }

    [Fact]
    public void Create_WithEmptyCode_Throws()
    {
        Assert.ThrowsAny<ArgumentException>(() => Organization.Create(
            Guid.CreateVersion7(),
            " ",
            Guid.CreateVersion7(),
            OrganizationType.ManagementCompany,
            "ООО «УК»",
            Since));
    }

    [Fact]
    public void City_Create_TrimsAndDeactivates()
    {
        var city = City.Create(Guid.CreateVersion7(), " PERM ", " Пермь ", "Asia/Yekaterinburg");

        Assert.Equal("PERM", city.Code);
        Assert.Equal("Пермь", city.Name);
        Assert.True(city.IsActive);

        city.Deactivate();

        Assert.False(city.IsActive);
    }

    private static Organization CreateOrganization(string? inn = null)
        => Organization.Create(
            Guid.CreateVersion7(),
            "alk",
            Guid.CreateVersion7(),
            OrganizationType.ManagementCompany,
            "ООО «АЛК»",
            Since,
            inn: inn);
}
