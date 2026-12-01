using DentalLocal.Domain.Common;

namespace DentalLocal.Domain.Entities;

/// <summary>
/// Единственная строка с временем последнего запуска фоновых обслуживающих задач (см. п. A3.4 плана
/// аудита безопасности) — раньше это были обычные поля процесса в
/// <c>DailyMaintenanceBackgroundService</c>, поэтому рестарт сервера обнулял счётчики и откладывал
/// реальный автобэкап (сервис думал, что бэкапа ещё не было, хотя вчера он уже прошёл).
/// </summary>
public class MaintenanceState : Entity
{
    public DateTimeOffset? LastBackupAt { get; private set; }
    public DateTimeOffset? LastIntegrityCheckAt { get; private set; }
    public DateTimeOffset? LastLowStockCheckAt { get; private set; }

    /// <summary>Еженедельный test-restore автобэкапа во временную БД (см. п. A3.2 плана аудита
    /// безопасности).</summary>
    public DateTimeOffset? LastBackupTestRestoreAt { get; private set; }

    private MaintenanceState()
    {
    }

    public static MaintenanceState CreateEmpty() => new();

    public void MarkBackup(DateTimeOffset at)
    {
        LastBackupAt = at;
        Touch();
    }

    public void MarkIntegrityCheck(DateTimeOffset at)
    {
        LastIntegrityCheckAt = at;
        Touch();
    }

    public void MarkLowStockCheck(DateTimeOffset at)
    {
        LastLowStockCheckAt = at;
        Touch();
    }

    public void MarkBackupTestRestore(DateTimeOffset at)
    {
        LastBackupTestRestoreAt = at;
        Touch();
    }
}
