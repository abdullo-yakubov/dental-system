using System.Text.Json;
using DentalLocal.Application.Common;
using DentalLocal.Domain.Entities;
using DentalLocal.Domain.Enums;
using DentalLocal.Domain.Repositories;

namespace DentalLocal.Infrastructure.Services;

public class NotificationService(IUnitOfWork unitOfWork) : INotificationService
{
    public async Task NotifyAsync(
        NotificationType type,
        NotificationSeverity severity,
        string messageKey,
        IReadOnlyList<string>? messageParams = null,
        string? relatedEntityType = null,
        Guid? relatedEntityId = null,
        CancellationToken cancellationToken = default)
    {
        var paramsJson = messageParams is { Count: > 0 } ? JsonSerializer.Serialize(messageParams) : null;

        var notification = Notification.Create(type, severity, messageKey, paramsJson, relatedEntityType, relatedEntityId);

        await unitOfWork.Notifications.AddAsync(notification, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);
    }
}
