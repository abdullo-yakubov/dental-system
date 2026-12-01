using DentalLocal.Domain.Entities;
using DentalLocal.Domain.Repositories;
using Microsoft.EntityFrameworkCore;

namespace DentalLocal.Persistence.Repositories;

public class NotificationRepository(DentalDbContext context) : RepositoryBase<Notification>(context), INotificationRepository
{
    public async Task<IReadOnlyList<Notification>> GetSinceAsync(DateTimeOffset since, CancellationToken cancellationToken = default) =>
        await Set.AsNoTracking()
            .Where(n => n.CreatedAt > since)
            .OrderByDescending(n => n.CreatedAt)
            .ToListAsync(cancellationToken);

    public async Task<int> GetUnreadCountAsync(CancellationToken cancellationToken = default) =>
        await Set.AsNoTracking().CountAsync(n => !n.IsRead, cancellationToken);

    public Task<int> MarkAllAsReadAsync(CancellationToken cancellationToken = default) =>
        Set.Where(n => !n.IsRead)
            .ExecuteUpdateAsync(s => s
                .SetProperty(n => n.IsRead, true)
                .SetProperty(n => n.ReadAt, DateTimeOffset.UtcNow), cancellationToken);
}
