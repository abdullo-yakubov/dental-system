using DentalLocal.Domain.Entities;

namespace DentalLocal.Domain.Repositories;

public interface IMaintenanceStateRepository
{
    /// <summary>Возвращает единственную строку состояния, создавая её при первом обращении.</summary>
    Task<MaintenanceState> GetOrCreateAsync(CancellationToken cancellationToken = default);
}
