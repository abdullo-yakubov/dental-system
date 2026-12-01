using DentalLocal.Shared.Enums;

namespace DentalLocal.Shared.Contracts.Auth;

/// <summary>Роль/ФИО в ответе — только для UI (скрытие пунктов меню); реальное разграничение прав
/// делается на сервере через AuthorizationBehavior, а не доверием клиенту (см. п. A2.4).</summary>
public sealed record SelectUserResponse(string Token, DateTimeOffset ExpiresAt, Guid UserId, string FullName, UserRole Role);
