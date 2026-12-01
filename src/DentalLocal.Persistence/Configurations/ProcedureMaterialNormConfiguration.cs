using DentalLocal.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DentalLocal.Persistence.Configurations;

public class ProcedureMaterialNormConfiguration : IEntityTypeConfiguration<ProcedureMaterialNorm>
{
    public void Configure(EntityTypeBuilder<ProcedureMaterialNorm> builder)
    {
        builder.ToTable("procedure_material_norms");

        builder.HasKey(n => n.Id);

        builder.Property(n => n.QuantityPerUnit).HasPrecision(18, 3).IsRequired();

        builder.HasOne(n => n.Procedure)
            .WithMany()
            .HasForeignKey(n => n.ProcedureId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(n => n.Material)
            .WithMany()
            .HasForeignKey(n => n.MaterialId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(n => new { n.ProcedureId, n.MaterialId }).IsUnique();
    }
}
