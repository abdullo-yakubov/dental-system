using DentalLocal.Domain.Entities;

namespace DentalLocal.Domain.Repositories;

public interface ICashShiftRepository : IRepository<CashShift>
{
    Task<CashShift?> GetOpenShiftAsync(CancellationToken cancellationToken = default);

    Task<(IReadOnlyList<CashShift> Items, int TotalCount)> SearchAsync(
        int page, int pageSize, CancellationToken cancellationToken = default);
}
