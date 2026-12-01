using DentalLocal.Domain.Entities;
using DentalLocal.Domain.Enums;

namespace DentalLocal.Domain.Repositories;

public interface IBackupRecordRepository : IRepository<BackupRecord>
{
    Task<IReadOnlyList<BackupRecord>> GetAllAsync(CancellationToken cancellationToken = default);

    Task<BackupRecord?> GetLatestAsync(CancellationToken cancellationToken = default);

    Task<IReadOnlyList<BackupRecord>> GetOlderThanAsync(DateTimeOffset threshold, CancellationToken cancellationToken = default);

    /// <summary>Последний валидный бэкап с заданным триггером — для еженедельного test-restore
    /// (см. п. A3.2 плана аудита безопасности) нужен именно автобэкап: только он расшифровывается
    /// машинным секретом без участия персонала.</summary>
    Task<BackupRecord?> GetLatestValidByTriggerAsync(BackupTrigger trigger, CancellationToken cancellationToken = default);
}
