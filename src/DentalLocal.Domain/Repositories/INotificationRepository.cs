using DentalLocal.Domain.Entities;

namespace DentalLocal.Domain.Repositories;

public interface INotificationRepository : IRepository<Notification>
{
    Task<IReadOnlyList<Notification>> GetSinceAsync(DateTimeOffset since, CancellationToken cancellationToken = default);

    Task<int> GetUnreadCountAsync(CancellationToken cancellationToken = default);

    /// <summary>Массовое обновление напрямую в БД (EF Core ExecuteUpdateAsync) — без загрузки сущностей
    /// в трекер, поэтому вызывающей стороне не нужно дополнительно вызывать SaveChangesAsync.</summary>
    Task<int> MarkAllAsReadAsync(CancellationToken cancellationToken = default);
}
