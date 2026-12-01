using DentalLocal.Domain.Entities;
using DentalLocal.Domain.Repositories;
using Microsoft.EntityFrameworkCore;

namespace DentalLocal.Persistence.Repositories;

public class ProcedureMaterialNormRepository(DentalDbContext context)
    : RepositoryBase<ProcedureMaterialNorm>(context), IProcedureMaterialNormRepository
{
    public async Task<IReadOnlyList<ProcedureMaterialNorm>> GetByProcedureIdAsync(
        Guid procedureId, CancellationToken cancellationToken = default) =>
        await Set.AsNoTracking()
            .Where(n => n.ProcedureId == procedureId)
            .ToListAsync(cancellationToken);
}
