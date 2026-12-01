using DentalLocal.Domain.Common;

namespace DentalLocal.Domain.Entities;

/// <summary>Журнал критических операций. Только вставка, изменение и удаление запрещены.</summary>
public class AuditLog : Entity, IImmutableRecord
{
    public DateTimeOffset OccurredAt { get; private set; }
    public string Action { get; private set; } = null!;
    public string? Entity { get; private set; }
    public Guid? EntityId { get; private set; }

    /// <summary>Сотрудник, выполнивший действие (см. п. A2.6 плана аудита безопасности) — null для
    /// действий без идентичности (станционный токен до выбора сотрудника, анонимные recovery-попытки).
    /// Проставляется централизованно в DentalDbContext.SaveChangesAsync из ICurrentUser, а не в
    /// каждом отдельном обработчике — см. <see cref="SetUserIdIfMissing"/>.</summary>
    public Guid? UserId { get; private set; }

    /// <summary>Произвольные детали события в формате JSON (маппится на jsonb).</summary>
    public string? DetailsJson { get; private set; }

    private AuditLog()
    {
    }

    public static AuditLog Create(string action, string? entity, Guid? entityId, string? detailsJson)
    {
        if (string.IsNullOrWhiteSpace(action))
            throw new ArgumentException("Действие обязательно для записи аудита.", nameof(action));

        return new AuditLog
        {
            Action = action,
            Entity = entity,
            EntityId = entityId,
            DetailsJson = detailsJson,
            OccurredAt = DateTimeOffset.UtcNow,
        };
    }

    /// <summary>Вызывается только из DentalDbContext.SaveChangesAsync — не проставляется в Create(),
    /// потому что на момент создания записи в отдельных обработчиках ICurrentUser не всегда удобно
    /// прокидывать (recovery-эндпоинты анонимны по определению), а сам факт «кто выполнил» одинаков
    /// для всех записей аудита в рамках одного запроса.</summary>
    public void SetUserIdIfMissing(Guid? userId)
    {
        if (UserId is null)
            UserId = userId;
    }
}
