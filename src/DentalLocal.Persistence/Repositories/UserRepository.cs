using DentalLocal.Domain.Entities;
using DentalLocal.Domain.Repositories;
using Microsoft.EntityFrameworkCore;

namespace DentalLocal.Persistence.Repositories;

public class UserRepository(DentalDbContext context) : RepositoryBase<User>(context), IUserRepository
{
    public async Task<IReadOnlyList<User>> GetActiveAsync(CancellationToken cancellationToken = default) =>
        await Set.AsNoTracking()
            .Where(u => u.IsActive && !u.IsArchived)
            .OrderBy(u => u.FullName)
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<User>> GetAllAsync(CancellationToken cancellationToken = default) =>
        await Set.AsNoTracking()
            .OrderBy(u => u.FullName)
            .ToListAsync(cancellationToken);

    public Task<bool> AnyAsync(CancellationToken cancellationToken = default) =>
        Set.AsNoTracking().AnyAsync(cancellationToken);

    public async Task<IReadOnlyList<User>> GetByPinHashAsync(
        string pinHash,
        CancellationToken cancellationToken = default) =>
        await Set
            .Where(u => u.PinHash == pinHash)
            .ToListAsync(cancellationToken);
}
