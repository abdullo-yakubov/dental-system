using DentalLocal.Application.Common;
using DentalLocal.Domain.Enums;
using DentalLocal.Domain.Repositories;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace DentalLocal.Infrastructure.BackgroundServices;

/// <summary>
/// Расписание всех трёх задач (см. п. A3.4 плана аудита безопасности) читается из персистентной
/// таблицы <c>maintenance_state</c> (<see cref="IMaintenanceStateRepository"/>), а не из полей
/// процесса — раньше рестарт сервера обнулял таймеры и откладывал реальный автобэкап (сервис думал,
/// что бэкапа ещё не было, хотя вчера он уже прошёл).
/// </summary>
public class DailyMaintenanceBackgroundService : BackgroundService
{
    private readonly IServiceProvider _serviceProvider;
    private readonly ILogger<DailyMaintenanceBackgroundService> _logger;

    public DailyMaintenanceBackgroundService(
        IServiceProvider serviceProvider,
        ILogger<DailyMaintenanceBackgroundService> logger)
    {
        _serviceProvider = serviceProvider;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("Daily Maintenance Background Service is starting.");

        // Wait a few seconds on startup to let migrations run and ports bind
        await Task.Delay(TimeSpan.FromSeconds(5), stoppingToken);

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                using var scope = _serviceProvider.CreateScope();
                var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
                var state = await unitOfWork.MaintenanceState.GetOrCreateAsync(stoppingToken);
                var now = DateTimeOffset.UtcNow;

                // 1. Daily auto backup (every 24 hours)
                if (state.LastBackupAt is null || now - state.LastBackupAt >= TimeSpan.FromHours(24))
                {
                    await RunDailyBackupAsync(stoppingToken);
                    state.MarkBackup(now);
                    await unitOfWork.SaveChangesAsync(stoppingToken);
                }

                // 2. File integrity check (every 12 hours)
                if (state.LastIntegrityCheckAt is null || now - state.LastIntegrityCheckAt >= TimeSpan.FromHours(12))
                {
                    await RunFileIntegrityCheckAsync(stoppingToken);
                    RunOrphanTempFileCleanup();
                    state.MarkIntegrityCheck(now);
                    await unitOfWork.SaveChangesAsync(stoppingToken);
                }

                // 3. Low stock check (every hour)
                if (state.LastLowStockCheckAt is null || now - state.LastLowStockCheckAt >= TimeSpan.FromHours(1))
                {
                    await RunLowStockCheckAsync(stoppingToken);
                    state.MarkLowStockCheck(now);
                    await unitOfWork.SaveChangesAsync(stoppingToken);
                }

                // 4. Еженедельный test-restore автобэкапа (см. п. A3.2 плана аудита безопасности)
                if (state.LastBackupTestRestoreAt is null || now - state.LastBackupTestRestoreAt >= TimeSpan.FromDays(7))
                {
                    await RunBackupTestRestoreAsync(stoppingToken);
                    state.MarkBackupTestRestore(now);
                    await unitOfWork.SaveChangesAsync(stoppingToken);
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error occurred during background maintenance cycle.");
            }

            // Sleep for 5 minutes before checking again
            await Task.Delay(TimeSpan.FromMinutes(5), stoppingToken);
        }

        _logger.LogInformation("Daily Maintenance Background Service is stopping.");
    }

    private async Task RunDailyBackupAsync(CancellationToken cancellationToken)
    {
        using var scope = _serviceProvider.CreateScope();
        var backupService = scope.ServiceProvider.GetRequiredService<IBackupService>();
        var notifications = scope.ServiceProvider.GetRequiredService<INotificationService>();

        _logger.LogInformation("Starting scheduled daily automatic backup...");
        try
        {
            await backupService.CreateBackupAsync(string.Empty, BackupTrigger.DailyAuto, "Scheduled daily auto-backup", cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to run scheduled daily backup.");

            // Фон должен быть виден персоналу, а не только в серверном логе (см. п. A3.5 плана
            // аудита безопасности) — упавший автобэкап это ровно тот случай, когда молчание в логе
            // означает, что клиника недели проживёт без единого свежего бэкапа и не узнает об этом.
            await notifications.NotifyAsync(
                NotificationType.BackupStatus,
                NotificationSeverity.Critical,
                "Notif_BackupFailed",
                [ex.Message],
                cancellationToken: cancellationToken);
        }
    }

    private async Task RunFileIntegrityCheckAsync(CancellationToken cancellationToken)
    {
        using var scope = _serviceProvider.CreateScope();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
        var notifications = scope.ServiceProvider.GetRequiredService<INotificationService>();

        _logger.LogInformation("Starting scheduled patient files integrity check...");

        // Resolve absolute root path
        var rootDir = Directory.GetCurrentDirectory();
        // Fallback checks
        var filesDir = Path.Combine(rootDir, "Data", "Files");
        if (!Directory.Exists(filesDir))
        {
            var env = scope.ServiceProvider.GetRequiredService<IHostEnvironment>();
            filesDir = Path.Combine(env.ContentRootPath, "Data", "Files");
        }

        try
        {
            var files = await unitOfWork.PatientFiles.GetAllAsync(cancellationToken);

            var missingCount = 0;
            var sizeMismatchCount = 0;

            foreach (var file in files)
            {
                var filePath = Path.Combine(filesDir, file.StoredPath);
                if (!File.Exists(filePath))
                {
                    _logger.LogWarning("File Integrity Check Failed: Patient file missing on disk. ID: {Id}, Name: {Name}, Expected Path: {Path}", file.Id, file.FileName, filePath);
                    missingCount++;
                }
                else
                {
                    var fileInfo = new FileInfo(filePath);
                    if (fileInfo.Length != file.SizeBytes)
                    {
                        _logger.LogWarning("File Integrity Check Failed: Patient file size mismatch. ID: {Id}, Name: {Name}, DB Size: {DbSize} bytes, Disk Size: {DiskSize} bytes", file.Id, file.FileName, file.SizeBytes, fileInfo.Length);
                        sizeMismatchCount++;
                    }
                }
            }

            if (missingCount == 0 && sizeMismatchCount == 0)
            {
                _logger.LogInformation("Patient files integrity check completed successfully. Checked {Count} files. All OK.", files.Count);
            }
            else
            {
                _logger.LogWarning("Patient files integrity check completed with errors. Missing files: {Missing}, Mismatching sizes: {Mismatches}.", missingCount, sizeMismatchCount);

                await notifications.NotifyAsync(
                    NotificationType.FileIntegrityIssue,
                    NotificationSeverity.Critical,
                    "Notif_FileIntegrityIssue",
                    [missingCount.ToString(), sizeMismatchCount.ToString()],
                    cancellationToken: cancellationToken);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to run patient files integrity check.");
        }
    }

    /// <summary>
    /// Уборка "сирот" из Temp/ — временных файлов, оставшихся от загрузки, прерванной между записью
    /// на диск и коммитом в БД (см. промпт 13 аудита: File.Move в целевой путь происходит только после
    /// успешного SaveChangesAsync, поэтому файл, переживший процесс дольше 24 часов в Temp/, точно
    /// не завершённая загрузка, а мусор от сбоя).
    /// </summary>
    private void RunOrphanTempFileCleanup()
    {
        try
        {
            var tempDir = Path.Combine(Directory.GetCurrentDirectory(), "Temp");
            if (!Directory.Exists(tempDir))
                return;

            var threshold = DateTime.UtcNow.AddHours(-24);
            var deletedCount = 0;

            foreach (var filePath in Directory.EnumerateFiles(tempDir, "upload_*"))
            {
                try
                {
                    if (File.GetLastWriteTimeUtc(filePath) < threshold)
                    {
                        File.Delete(filePath);
                        deletedCount++;
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Не удалось удалить временный файл-сироту {Path}.", filePath);
                }
            }

            if (deletedCount > 0)
            {
                _logger.LogInformation("Уборка временных файлов: удалено {Count} файлов-сирот старше 24 часов.", deletedCount);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to run orphan temp file cleanup.");
        }
    }

    private async Task RunBackupTestRestoreAsync(CancellationToken cancellationToken)
    {
        using var scope = _serviceProvider.CreateScope();
        var backupService = scope.ServiceProvider.GetRequiredService<IBackupService>();
        var notifications = scope.ServiceProvider.GetRequiredService<INotificationService>();

        _logger.LogInformation("Starting weekly backup test-restore...");
        try
        {
            var succeeded = await backupService.TestRestoreLatestAutoBackupAsync(cancellationToken);
            if (!succeeded)
            {
                await notifications.NotifyAsync(
                    NotificationType.BackupStatus,
                    NotificationSeverity.Critical,
                    "Notif_BackupTestRestoreFailed",
                    cancellationToken: cancellationToken);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to run weekly backup test-restore.");
        }
    }

    private async Task RunLowStockCheckAsync(CancellationToken cancellationToken)
    {
        using var scope = _serviceProvider.CreateScope();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
        var notifications = scope.ServiceProvider.GetRequiredService<INotificationService>();

        _logger.LogInformation("Starting scheduled low stock check...");
        try
        {
            var lowStockMaterials = await unitOfWork.Materials.GetLowStockAsync(cancellationToken);
            if (lowStockMaterials.Any())
            {
                _logger.LogWarning("Low Stock Warning: The following materials are below their minimum threshold:");
                foreach (var material in lowStockMaterials)
                {
                    _logger.LogWarning("- {Name}: Current Stock: {Quantity} {Unit}, Min Threshold: {Min}", material.Name, material.QuantityInStock, material.Unit, material.MinStockThreshold);

                    await notifications.NotifyAsync(
                        NotificationType.LowStock,
                        NotificationSeverity.Warning,
                        "Notif_LowStock",
                        [material.Name, material.QuantityInStock.ToString("0.###"), material.Unit],
                        relatedEntityType: "Material",
                        relatedEntityId: material.Id,
                        cancellationToken: cancellationToken);
                }
            }
            else
            {
                _logger.LogInformation("Low stock check completed. No materials below threshold.");
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to run low stock check.");
        }
    }
}
