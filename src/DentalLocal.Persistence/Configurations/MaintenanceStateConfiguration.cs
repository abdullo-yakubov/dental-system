using DentalLocal.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DentalLocal.Persistence.Configurations;

public class MaintenanceStateConfiguration : IEntityTypeConfiguration<MaintenanceState>
{
    public void Configure(EntityTypeBuilder<MaintenanceState> builder)
    {
        builder.ToTable("maintenance_state");

        builder.HasKey(m => m.Id);
    }
}
