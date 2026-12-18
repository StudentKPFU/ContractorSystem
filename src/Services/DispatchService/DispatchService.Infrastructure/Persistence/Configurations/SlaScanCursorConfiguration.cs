using DispatchService.Infrastructure.Sla;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DispatchService.Infrastructure.Persistence.Configurations;

/// <summary>
/// Конфигурация таблицы <c>sla_scan_cursor</c>.
/// </summary>
public sealed class SlaScanCursorConfiguration : IEntityTypeConfiguration<SlaScanCursor>
{
    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<SlaScanCursor> builder)
    {
        builder.ToTable("sla_scan_cursor");

        builder.HasKey(cursor => cursor.ScannerName);

        builder.Property(cursor => cursor.ScannerName).HasColumnName("scanner_name").HasMaxLength(64).IsRequired();
        builder.Property(cursor => cursor.LastScannedDeadline).HasColumnName("last_scanned_deadline");
        builder.Property(cursor => cursor.UpdatedAt).HasColumnName("updated_at").IsRequired();
    }
}
