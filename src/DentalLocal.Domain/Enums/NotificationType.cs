namespace DentalLocal.Domain.Enums;

public enum NotificationType : short
{
    LowStock = 1,
    FileIntegrityIssue = 2,
    BackupStatus = 3,
    LabOrderOverdue = 4,
    ReminderOverdue = 5,
    PatientBirthday = 6,
    MaterialExpiring = 7,
    WaitingListCandidate = 8,
    Custom = 9,
}
