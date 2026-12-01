using DentalLocal.Domain.Enums;

namespace DentalLocal.Application.Common;

/// <summary>
/// Порт для отправки уведомлений персоналу клиники (см. Agent C, C1.1). Реализация в Infrastructure
/// сохраняет уведомление и коммитит его немедленно — вызывающий код (фоновые джобы, обработчики
/// команд после собственного SaveChanges) не должен ждать отдельного commit.
/// Не использовать внутри транзакции, которая может откатиться — уведомление о ней не должно
/// пережить откат родительской операции (в отличие от IMaterialConsumptionService).
/// </summary>
public interface INotificationService
{
    Task NotifyAsync(
        NotificationType type,
        NotificationSeverity severity,
        string messageKey,
        IReadOnlyList<string>? messageParams = null,
        string? relatedEntityType = null,
        Guid? relatedEntityId = null,
        CancellationToken cancellationToken = default);
}
