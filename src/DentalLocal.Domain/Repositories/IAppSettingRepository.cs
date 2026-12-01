using DentalLocal.Domain.Entities;

namespace DentalLocal.Domain.Repositories;

public interface IAppSettingRepository
{
    Task<AppSetting?> GetAsync(string key, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<AppSetting>> GetAllAsync(CancellationToken cancellationToken = default);

    Task UpsertAsync(string key, string? value, CancellationToken cancellationToken = default);

    /// <summary>Удаляет настройку, если она есть — используется для одноразовых миграций секретов
    /// из БД в DPAPI (см. HmacTokenService, п. A1.4 аудита безопасности). No-op, если ключа нет.</summary>
    Task DeleteAsync(string key, CancellationToken cancellationToken = default);
}
