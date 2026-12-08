using NSIService.Domain.Employees;
using Xunit;

namespace Domain.Tests.Nsi;

/// <summary>
/// Инварианты сотрудника: увольнение закрывает запись и не отменяется.
/// </summary>
public sealed class EmployeeTests
{
    private static readonly DateTimeOffset Hired = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Create_StartsActiveWithLeadFlag()
    {
        var employee = CreateEmployee(canBeLead: true);

        Assert.Equal(EmployeeStatus.Active, employee.Status);
        Assert.True(employee.CanBeLead);
        Assert.Null(employee.ValidTo);
    }

    [Fact]
    public void Dismiss_ClosesRecord()
    {
        var employee = CreateEmployee();
        var dismissedAt = Hired.AddYears(1);

        employee.Dismiss(dismissedAt);

        Assert.Equal(EmployeeStatus.Dismissed, employee.Status);
        Assert.Equal(dismissedAt, employee.ValidTo);
        Assert.Equal(dismissedAt, employee.UpdatedAt);
    }

    [Fact]
    public void Activate_AfterDismiss_Throws()
    {
        var employee = CreateEmployee();
        employee.Dismiss(Hired.AddYears(1));

        Assert.Throws<InvalidOperationException>(() => employee.Activate(Hired.AddYears(2)));
    }

    [Fact]
    public void Dismiss_BeforeHireDate_Throws()
    {
        var employee = CreateEmployee();

        Assert.Throws<ArgumentOutOfRangeException>(() => employee.Dismiss(Hired.AddDays(-1)));
    }

    [Fact]
    public void Create_WithEmptyOrganization_Throws()
    {
        Assert.ThrowsAny<ArgumentException>(
            () => Employee.Create(Guid.CreateVersion7(), Guid.Empty, "Иванов", EmployeeRole.Worker, Hired));
    }

    private static Employee CreateEmployee(bool canBeLead = false)
        => Employee.Create(
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            "Иванов Иван",
            EmployeeRole.Worker,
            Hired,
            canBeLead);
}
