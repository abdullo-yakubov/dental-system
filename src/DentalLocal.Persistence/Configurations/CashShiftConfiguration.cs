using DentalLocal.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DentalLocal.Persistence.Configurations;

public class CashShiftConfiguration : IEntityTypeConfiguration<CashShift>
{
    public void Configure(EntityTypeBuilder<CashShift> builder)
    {
        builder.ToTable("cash_shifts");

        builder.HasKey(s => s.Id);

        builder.Property(s => s.OpenedByName).HasMaxLength(255).IsRequired();
        builder.Property(s => s.ClosedByName).HasMaxLength(255);
        builder.Property(s => s.OpeningCashAmount).HasPrecision(18, 2).IsRequired();
        builder.Property(s => s.ClosingCashAmount).HasPrecision(18, 2);
        builder.Property(s => s.Notes).HasColumnType("text");

        builder.HasIndex(s => s.OpenedAt);
        builder.HasIndex(s => s.ClosedAt);
    }
}
