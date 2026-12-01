using DentalLocal.Domain.Common;
using DentalLocal.Domain.Enums;

namespace DentalLocal.Domain.Entities;

/// <summary>
/// Сотрудник клиники (см. п. A2.1 плана аудита безопасности) — второй уровень входа поверх общего
/// PIN клиники (см. [[0003-single-pin-to-users]]): плитка с именем + личный PIN. Soft delete, а не
/// физическое удаление — записи <see cref="AuditLog"/> и другие сущности ссылаются на <see cref="Id"/>
/// сотрудника, и эта связь не должна рваться после увольнения.
/// </summary>
public class User : Entity
{
    public string FullName { get; private set; } = null!;
    public UserRole Role { get; private set; }

    /// <summary>Хэш личного PIN — тот же формат/алгоритм, что и у общего кода доступа клиники
    /// (см. Application.Common.PasswordHasher, PBKDF2).</summary>
    public string PinHash { get; private set; } = null!;

    public bool IsActive { get; private set; } = true;
    public bool IsArchived { get; private set; }

    private User()
    {
    }

    public static User Create(string fullName, UserRole role, string pinHash)
    {
        ValidateFullName(fullName);
        if (string.IsNullOrWhiteSpace(pinHash))
            throw new ArgumentException("Хэш PIN обязателен.", nameof(pinHash));

        return new User
        {
            FullName = fullName.Trim(),
            Role = role,
            PinHash = pinHash,
            IsActive = true,
        };
    }

    public void Rename(string fullName)
    {
        ValidateFullName(fullName);
        FullName = fullName.Trim();
        Touch();
    }

    public void ChangeRole(UserRole role)
    {
        Role = role;
        Touch();
    }

    public void SetPinHash(string pinHash)
    {
        if (string.IsNullOrWhiteSpace(pinHash))
            throw new ArgumentException("Хэш PIN обязателен.", nameof(pinHash));

        PinHash = pinHash;
        Touch();
    }

    public void Deactivate()
    {
        IsActive = false;
        Touch();
    }

    public void Activate()
    {
        IsActive = true;
        Touch();
    }

    public void Archive()
    {
        IsArchived = true;
        IsActive = false;
        Touch();
    }

    private static void ValidateFullName(string fullName)
    {
        if (string.IsNullOrWhiteSpace(fullName))
            throw new ArgumentException("ФИО сотрудника обязательно.", nameof(fullName));
    }
}
