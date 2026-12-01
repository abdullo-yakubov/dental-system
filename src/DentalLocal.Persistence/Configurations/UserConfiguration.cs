using DentalLocal.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DentalLocal.Persistence.Configurations;

public class UserConfiguration : IEntityTypeConfiguration<User>
{
    public void Configure(EntityTypeBuilder<User> builder)
    {
        builder.ToTable("users");

        builder.HasKey(u => u.Id);

        builder.Property(u => u.FullName).HasMaxLength(255).IsRequired();
        builder.Property(u => u.Role).IsRequired();
        builder.Property(u => u.PinHash).HasMaxLength(512).IsRequired();

        builder.HasIndex(u => u.IsArchived);
    }
}
