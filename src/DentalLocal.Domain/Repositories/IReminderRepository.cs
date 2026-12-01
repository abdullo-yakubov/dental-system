using DentalLocal.Domain.Entities;

namespace DentalLocal.Domain.Repositories;

public interface IReminderRepository : IRepository<Reminder>
{
    /// <summary>Незавершённые напоминания, дата которых уже прошла (см. Agent C, C2.5 — активные напоминания).</summary>
    Task<IReadOnlyList<Reminder>> GetOverdueAsync(DateTimeOffset asOf, CancellationToken cancellationToken = default);
}
