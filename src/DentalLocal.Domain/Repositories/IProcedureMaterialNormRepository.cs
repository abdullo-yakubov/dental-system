using DentalLocal.Domain.Entities;

namespace DentalLocal.Domain.Repositories;

public interface IProcedureMaterialNormRepository : IRepository<ProcedureMaterialNorm>
{
    Task<IReadOnlyList<ProcedureMaterialNorm>> GetByProcedureIdAsync(Guid procedureId, CancellationToken cancellationToken = default);
}
