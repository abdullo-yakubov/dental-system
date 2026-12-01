using DentalLocal.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DentalLocal.Persistence.Configurations;

public class NotificationConfiguration : IEntityTypeConfiguration<Notification>
{
    public void Configure(EntityTypeBuilder<Notification> builder)
    {
        builder.ToTable("notifications");

        builder.HasKey(n => n.Id);

        builder.Property(n => n.Type).IsRequired();
        builder.Property(n => n.Severity).IsRequired();
        builder.Property(n => n.MessageKey).HasMaxLength(100).IsRequired();
        // "text", не "jsonb" — см. фикс аналогичного бага для AuditLog.DetailsJson (Npgsql +
        // EF Core snake_case конвенция конфликтовали с jsonb-мэппингом обычной string-колонки).
        builder.Property(n => n.MessageParamsJson).HasColumnType("text");
        builder.Property(n => n.RelatedEntityType).HasMaxLength(100);

        builder.HasIndex(n => n.CreatedAt);
        builder.HasIndex(n => n.IsRead);
    }
}
