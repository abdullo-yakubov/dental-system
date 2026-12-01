using DentalLocal.Shared.Enums;

namespace DentalLocal.Shared.Contracts.Notifications;

public sealed record NotificationDto(
    Guid Id,
    NotificationType Type,
    NotificationSeverity Severity,
    string MessageKey,
    IReadOnlyList<string>? MessageParams,
    string? RelatedEntityType,
    Guid? RelatedEntityId,
    bool IsRead,
    DateTimeOffset CreatedAt);

public sealed record NotificationsFeedDto(
    IReadOnlyList<NotificationDto> Notifications,
    int UnreadCount,
    DateTimeOffset ServerTime);
