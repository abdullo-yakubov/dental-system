using DentalLocal.Domain.Enums;

namespace DentalLocal.Application.Common;

/// <summary>Стартовая матрица прав (см. п. A2.5 плана аудита безопасности,
/// `docs/TZ_Audit_And_Completion_Plan.md`) — первое приближение, подлежит уточнению с клиникой.
/// Финансовая аналитика для роли Doctor допущена на уровне permission (видит экран), но должна быть
/// отфильтрована по своему врачу на уровне хендлера/запроса — это ответственность конкретного
/// query-хендлера, а не этого класса (behavior не знает, что значит «своя» аналитика).</summary>
public static class PermissionPolicy
{
    private static readonly Dictionary<Permission, UserRole[]> AllowedRoles = new()
    {
        [Permission.RecordClinicalData] = [UserRole.Admin, UserRole.Doctor],
        [Permission.ViewFinancialAnalytics] = [UserRole.Admin, UserRole.Doctor],
        [Permission.ManagePricingAndMaterials] = [UserRole.Admin],
        [Permission.ManageSettingsAndBackups] = [UserRole.Admin],
        [Permission.ManageUsers] = [UserRole.Admin],
    };

    /// <summary>role == null означает «сотрудник ещё не выбран» (станционный токен) — запрещено для
    /// любого нормируемого разрешения, даже если бы Admin был единственной ролью в системе.</summary>
    public static bool IsAllowed(UserRole? role, Permission permission)
    {
        if (role is null)
            return false;

        return AllowedRoles.TryGetValue(permission, out var roles) && roles.Contains(role.Value);
    }
}
