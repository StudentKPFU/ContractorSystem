using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NSIService.Domain.Employees;

namespace NSIService.Infrastructure.Persistence.Configurations;

/// <summary>
/// Конфигурация таблицы <c>team_member</c>.
/// </summary>
public sealed class TeamMemberConfiguration : IEntityTypeConfiguration<TeamMember>
{
    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<TeamMember> builder)
    {
        builder.ToTable("team_member");

        builder.HasKey(member => new { member.TeamId, member.EmployeeId });
        builder.Property(member => member.TeamId).HasColumnName("team_id");
        builder.Property(member => member.EmployeeId).HasColumnName("employee_id");
        builder.Property(member => member.RoleInTeam)
            .HasColumnName("role_in_team").HasConversion<string>().HasMaxLength(32).IsRequired();
        builder.Property(member => member.IsActive).HasColumnName("is_active").IsRequired();
        builder.Property(member => member.JoinedAt).HasColumnName("joined_at").IsRequired();
        builder.Property(member => member.LeftAt).HasColumnName("left_at");

        builder.HasIndex(member => member.EmployeeId).HasDatabaseName("ix_team_member_employee");

        builder
            .HasOne<ContractorTeam>()
            .WithMany()
            .HasForeignKey(member => member.TeamId)
            .HasConstraintName("fk_team_member_team")
            .OnDelete(DeleteBehavior.Cascade);

        builder
            .HasOne<Employee>()
            .WithMany()
            .HasForeignKey(member => member.EmployeeId)
            .HasConstraintName("fk_team_member_employee")
            .OnDelete(DeleteBehavior.Restrict);
    }
}
