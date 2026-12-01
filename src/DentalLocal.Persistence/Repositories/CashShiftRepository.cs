using DentalLocal.Domain.Entities;
using DentalLocal.Domain.Repositories;
using Microsoft.EntityFrameworkCore;

namespace DentalLocal.Persistence.Repositories;

public class CashShiftRepository(DentalDbContext context) : RepositoryBase<CashShift>(context), ICashShiftRepository
{
    public Task<CashShift?> GetOpenShiftAsync(CancellationToken cancellationToken = default) =>
        Set.AsNoTracking().FirstOrDefaultAsync(s => s.ClosedAt == null, cancellationToken);

    public async Task<(IReadOnlyList<CashShift> Items, int TotalCount)> SearchAsync(
        int page, int pageSize, CancellationToken cancellationToken = default)
    {
        var query = Set.AsNoTracking().OrderByDescending(s => s.OpenedAt);

        var totalCount = await query.CountAsync(cancellationToken);
        var items = await query.Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(cancellationToken);

        return (items, totalCount);
    }
}
