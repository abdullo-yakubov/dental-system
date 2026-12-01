namespace DentalLocal.Domain.Enums;

/// <summary>Роль сотрудника — определяет права по стартовой матрице (см. п. A2.5 плана аудита
/// безопасности, `docs/TZ_Audit_And_Completion_Plan.md`). Значения намеренно не флаги — иерархии
/// вида Admin ⊃ Doctor нет, это разные наборы допустимых действий.</summary>
public enum UserRole
{
    Admin = 0,
    Doctor = 1,
    Receptionist = 2,
}
