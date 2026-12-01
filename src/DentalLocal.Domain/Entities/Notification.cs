using DentalLocal.Domain.Common;
using DentalLocal.Domain.Enums;

namespace DentalLocal.Domain.Entities;

/// <summary>
/// Уведомление для персонала клиники (см. Agent C, спринт C1.1 — низкие остатки, целостность файлов,
/// статус бэкапа, просрочка LabOrder, просроченные напоминания и т.д. раньше уходили только в серверный
/// лог, который персонал никогда не открывает).
/// </summary>
public class Notification : Entity
{
    public NotificationType Type { get; private set; }
    public NotificationSeverity Severity { get; private set; }

    /// <summary>Ключ локализации (например "Notif_LowStock") — текст рендерится на клиенте через
    /// IStringLocalizer, а не хранится готовой строкой, чтобы работать во всех языках интерфейса.</summary>
    public string MessageKey { get; private set; } = null!;

    /// <summary>Параметры подстановки в локализованную строку, сериализованные как JSON-массив строк.</summary>
    public string? MessageParamsJson { get; private set; }

    public string? RelatedEntityType { get; private set; }
    public Guid? RelatedEntityId { get; private set; }

    public bool IsRead { get; private set; }
    public DateTimeOffset? ReadAt { get; private set; }

    private Notification()
    {
    }

    public static Notification Create(
        NotificationType type,
        NotificationSeverity severity,
        string messageKey,
        string? messageParamsJson = null,
        string? relatedEntityType = null,
        Guid? relatedEntityId = null)
    {
        if (string.IsNullOrWhiteSpace(messageKey))
            throw new ArgumentException("Ключ сообщения уведомления обязателен.", nameof(messageKey));

        return new Notification
        {
            Type = type,
            Severity = severity,
            MessageKey = messageKey.Trim(),
            MessageParamsJson = messageParamsJson,
            RelatedEntityType = relatedEntityType,
            RelatedEntityId = relatedEntityId,
            IsRead = false,
        };
    }

    public void MarkAsRead()
    {
        if (IsRead)
            return;

        IsRead = true;
        ReadAt = DateTimeOffset.UtcNow;
        Touch();
    }
}
