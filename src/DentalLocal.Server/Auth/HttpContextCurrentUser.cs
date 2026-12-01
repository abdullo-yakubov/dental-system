using DentalLocal.Application.Common;
using DentalLocal.Domain.Enums;

namespace DentalLocal.Server.Auth;

/// <summary>
/// Читает идентичность, которую <see cref="Middleware.BearerAuthMiddleware"/> положил в
/// <see cref="HttpContext.Items"/> после проверки токена (см. п. A2.4 плана аудита безопасности).
/// Scoped — резолвится заново на каждый запрос, как и полагается для per-request state.
/// </summary>
public sealed class HttpContextCurrentUser(IHttpContextAccessor httpContextAccessor) : ICurrentUser
{
    public const string UserIdItemKey = "CurrentUser.UserId";
    public const string RoleItemKey = "CurrentUser.Role";

    public Guid? UserId => httpContextAccessor.HttpContext?.Items[UserIdItemKey] as Guid?;

    public UserRole? Role => httpContextAccessor.HttpContext?.Items[RoleItemKey] as UserRole?;
}
