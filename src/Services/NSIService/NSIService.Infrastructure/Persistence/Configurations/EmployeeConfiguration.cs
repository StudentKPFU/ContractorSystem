using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NSIService.Domain.Employees;
using NSIService.Domain.Organizations;

namespace NSIService.Infrastructure.Persistence.Configurations;

/// <summary>
/// Конфигурация таблицы <c>employee</c>.
/// </summary>
public sealed class EmployeeConfiguration : IEntityTypeConfiguration<Employee>
{
    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<Employee> builder)
    {
        builder.ToTable("employee");

        builder.HasKey(employee => employee.Id);
        builder.Property(employee => employee.Id).HasColumnName("id");
        builder.Property(employee => employee.OrganizationId).HasColumnName("organization_id").IsRequired();
        builder.Property(employee => employee.DisplayName).HasColumnName("display_name").HasMaxLength(200).IsRequired();
        builder.Property(employee => employee.Role)
            .HasColumnName("role").HasConversion<string>().HasMaxLength(32).IsRequired();
        builder.Property(employee => employee.CanBeLead).HasColumnName("can_be_lead").IsRequired();
        builder.Property(employee => employee.Status)
            .HasColumnName("status").HasConversion<string>().HasMaxLength(32).IsRequired();
        builder.Property(employee => employee.ValidFrom).HasColumnName("valid_from").IsRequired();
        builder.Property(employee => employee.ValidTo).HasColumnName("valid_to");
        builder.Property(employee => employee.UpdatedAt).HasColumnName("updated_at").IsRequired();

        builder.HasIndex(employee => new { employee.OrganizationId, employee.Status })
            .HasDatabaseName("ix_employee_organization_status");

        builder
            .HasOne<Organization>()
            .WithMany()
            .HasForeignKey(employee => employee.OrganizationId)
            .HasConstraintName("fk_employee_organization")
            .OnDelete(DeleteBehavior.Restrict);
    }
}
