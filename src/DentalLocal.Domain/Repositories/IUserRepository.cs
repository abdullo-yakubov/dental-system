using DentalLocal.Domain.Entities;

namespace DentalLocal.Domain.Repositories;

public interface IUserRepository : IRepository<User>
{
    /// <summary>Активные (не архивные) сотрудники для экрана выбора сотрудника (плитки) — см. п. A2.2.</summary>
    Task<IReadOnlyList<User>> GetActiveAsync(CancellationToken cancellationToken = default);

    /// <summary>Все сотрудники, включая деактивированных/архивных — для экрана управления пользователями
    /// (Admin-only, см. п. A2.5).</summary>
    Task<IReadOnlyList<User>> GetAllAsync(CancellationToken cancellationToken = default);

    /// <summary>Tracked employees sharing an exact PIN hash. Used for synchronized PIN rotation.</summary>
    Task<IReadOnlyList<User>> GetByPinHashAsync(string pinHash, CancellationToken cancellationToken = default);

    Task<bool> AnyAsync(CancellationToken cancellationToken = default);
}
