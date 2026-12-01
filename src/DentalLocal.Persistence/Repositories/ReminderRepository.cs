using DentalLocal.Domain.Entities;
using DentalLocal.Domain.Repositories;
using Microsoft.EntityFrameworkCore;

namespace DentalLocal.Persistence.Repositories;

public class ReminderRepository(DentalDbContext context) : RepositoryBase<Reminder>(context), IReminderRepository
{
    public async Task<IReadOnlyList<Reminder>> GetOverdueAsync(DateTimeOffset asOf, CancellationToken cancellationToken = default) =>
        await Set.AsNoTracking()
            .Where(r => !r.IsCompleted && r.ReminderDate < asOf)
            .ToListAsync(cancellationToken);
}
