using DentalLocal.Domain.Enums;

namespace DentalLocal.Application.Common;

/// <summary>
/// Сотрудник, выполняющий текущий запрос — берётся из идентичности bearer-токена (см. <see cref="ITokenService"/>,
/// п. A2.4 плана аудита безопасности). Реализация живёт в Server (нужен HttpContext), а не здесь —
/// Application только потребляет интерфейс через <c>AuthorizationBehavior</c> и хендлеры, которые
/// пишут <c>AuditLog.UserId</c>.
/// </summary>
public interface ICurrentUser
{
    /// <summary>null, если запрос выполнен «станционным» токеном (общий PIN клиники, сотрудник ещё
    /// не выбран на экране плиток — см. [[0003-single-pin-to-users]]) или анонимно.</summary>
    Guid? UserId { get; }

    UserRole? Role { get; }

    bool HasIdentity => UserId is not null;
}
