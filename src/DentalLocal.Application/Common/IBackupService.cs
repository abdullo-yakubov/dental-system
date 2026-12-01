using DentalLocal.Domain.Enums;

namespace DentalLocal.Application.Common;

/// <summary>
/// Service responsible for managing PostgreSQL database backup and restore operations with AES-256 encryption.
/// </summary>
public interface IBackupService
{
    /// <summary>
    /// <paramref name="trigger"/> — явный, а не выводится эвристикой по тексту <paramref name="note"/>
    /// (см. п. A3.1 плана аудита безопасности: раньше категория бэкапа определялась по
    /// note.Contains("auto")/Contains("restore") — ручной бэкап со словом «auto» в заметке уходил не
    /// в ту категорию/папку).
    /// </summary>
    Task<string> CreateBackupAsync(string pin, BackupTrigger trigger, string? note = null, CancellationToken cancellationToken = default);
    Task RestoreBackupAsync(string pin, string backupFileName, CancellationToken cancellationToken = default);
    Task<bool> ValidateBackupIntegrityAsync(string backupFileName, CancellationToken cancellationToken = default);

    /// <summary>Еженедельное восстановление последнего автобэкапа во временную БД, с записью
    /// результата (см. п. A3.2 плана аудита безопасности).</summary>
    Task<bool> TestRestoreLatestAutoBackupAsync(CancellationToken cancellationToken = default);
}

/// <summary>
/// Абстракция над применением EF Core миграций — нужна Infrastructure (BackupService.RestoreBackupAsync,
/// который обязан прогнать миграции после pg_restore), но Infrastructure не может напрямую ссылаться
/// на Persistence по правилам слоёв (см. CLAUDE.md), поэтому реализация внедряется из Persistence.
/// </summary>
public interface IDatabaseMigrator
{
    Task MigrateAsync(CancellationToken cancellationToken = default);
}
