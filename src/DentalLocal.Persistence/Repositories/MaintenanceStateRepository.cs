using DentalLocal.Domain.Entities;
using DentalLocal.Domain.Repositories;
using Microsoft.EntityFrameworkCore;

namespace DentalLocal.Persistence.Repositories;

public class MaintenanceStateRepository(DentalDbContext context) : IMaintenanceStateRepository
{
    public async Task<MaintenanceState> GetOrCreateAsync(CancellationToken cancellationToken = default)
    {
        var existing = await context.MaintenanceStates.FirstOrDefaultAsync(cancellationToken);
        if (existing is not null)
            return existing;

        var created = MaintenanceState.CreateEmpty();
        await context.MaintenanceStates.AddAsync(created, cancellationToken);
        await context.SaveChangesAsync(cancellationToken);

        return created;
    }
}
