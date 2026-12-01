using DentalLocal.Application.Common;
using DentalLocal.Domain.Enums;
using DentalLocal.Domain.Repositories;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace DentalLocal.Infrastructure.BackgroundServices;

/// <summary>
/// Просроченные напоминания и дни рождения пациентов (см. Agent C, C1.1/C2.5) — раньше напоминания
/// создавались вручную и читались пассивно, из-за чего легко пропускались. Проверка напоминаний раз
/// в минуту, дней рождения — раз в сутки; оба канала уходят в INotificationService, а не только в лог.
/// </summary>
public class ReminderNotificationBackgroundService(
    IServiceProvider serviceProvider,
    ILogger<ReminderNotificationBackgroundService> logger) : BackgroundService
{
    private static readonly TimeSpan ReminderCheckInterval = TimeSpan.FromMinutes(1);
    private static readonly TimeSpan BirthdayCheckInterval = TimeSpan.FromHours(24);

    // Состояние в памяти намеренно: избежать повторного уведомления об одном и том же просроченном
    // напоминании/дне рождения при каждом проходе таймера. Перезапуск сервера сбрасывает — приемлемо,
    // это не источник истины (Reminder.IsCompleted/дата остаются в БД).
    private readonly HashSet<Guid> _notifiedReminderIds = [];
    private DateTime _lastBirthdayCheckDate = DateTime.MinValue;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        logger.LogInformation("Reminder Notification Background Service is starting.");

        await Task.Delay(TimeSpan.FromSeconds(10), stoppingToken);

        using var timer = new PeriodicTimer(ReminderCheckInterval);

        try
        {
            while (await timer.WaitForNextTickAsync(stoppingToken))
            {
                try
                {
                    await CheckOverdueRemindersAsync(stoppingToken);

                    var today = DateTime.UtcNow.Date;
                    if (today - _lastBirthdayCheckDate >= BirthdayCheckInterval)
                    {
                        await CheckBirthdaysAsync(stoppingToken);
                        _lastBirthdayCheckDate = today;
                    }
                }
                catch (Exception ex)
                {
                    logger.LogError(ex, "Error occurred during reminder notification cycle.");
                }
            }
        }
        catch (OperationCanceledException)
        {
            // Штатная остановка сервиса.
        }

        logger.LogInformation("Reminder Notification Background Service is stopping.");
    }

    private async Task CheckOverdueRemindersAsync(CancellationToken cancellationToken)
    {
        using var scope = serviceProvider.CreateScope();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
        var notifications = scope.ServiceProvider.GetRequiredService<INotificationService>();

        var overdue = await unitOfWork.Reminders.GetOverdueAsync(DateTimeOffset.UtcNow, cancellationToken);

        foreach (var reminder in overdue)
        {
            if (!_notifiedReminderIds.Add(reminder.Id))
                continue;

            await notifications.NotifyAsync(
                NotificationType.ReminderOverdue,
                NotificationSeverity.Warning,
                "Notif_ReminderOverdue",
                [reminder.Title],
                "Reminder",
                reminder.Id,
                cancellationToken);
        }
    }

    private async Task CheckBirthdaysAsync(CancellationToken cancellationToken)
    {
        using var scope = serviceProvider.CreateScope();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
        var notifications = scope.ServiceProvider.GetRequiredService<INotificationService>();

        var today = DateTime.UtcNow;
        var patients = await unitOfWork.Patients.GetWithBirthdayOnAsync(today.Month, today.Day, cancellationToken);

        foreach (var patient in patients)
        {
            await notifications.NotifyAsync(
                NotificationType.PatientBirthday,
                NotificationSeverity.Info,
                "Notif_PatientBirthday",
                [$"{patient.LastName} {patient.FirstName}"],
                "Patient",
                patient.Id,
                cancellationToken);
        }
    }
}
