namespace DentalLocal.Shared.Enums;

/// <summary>Зеркало DentalLocal.Domain.Enums.UserRole для Client/Server DTO — см. конвенцию
/// «Domain/Shared enum name clashes» в CLAUDE.md: Application-хендлеры явно кастуют между ними.</summary>
public enum UserRole
{
    Admin = 0,
    Doctor = 1,
    Receptionist = 2,
}
