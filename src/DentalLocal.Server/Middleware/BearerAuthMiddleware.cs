using DentalLocal.Application.Common;
using DentalLocal.Domain.Repositories;
using DentalLocal.Domain.Enums;
using DentalLocal.Server.Auth;
using DentalLocal.Shared.Common;
using Microsoft.AspNetCore.Http;

namespace DentalLocal.Server.Middleware;

/// <summary>
/// Проверяет Bearer-токен для всех эндпоинтов под /api/v1, кроме входа. Backend слушает только 127.0.0.1
/// (см. п.17 ТЗ) — этой проверки достаточно, полноценный ASP.NET Core Identity/Authorization не нужен
/// для однопользовательской локальной системы.
/// </summary>
public sealed class BearerAuthMiddleware(RequestDelegate next)
{
    private static readonly string[] AnonymousPaths =
        [ApiRoutes.Auth.Login, ApiRoutes.System.Health, ApiRoutes.Auth.ResetWithRecoveryCode];

    public async Task InvokeAsync(
        HttpContext context,
        ITokenService tokenService,
        IUserRepository users)
    {
        var path = context.Request.Path.Value ?? string.Empty;

        // Отдача файла по подписанной ссылке (см. FilesEndpoints.cs) — единственный путь под /api/v1,
        // проверяющий доступ самостоятельно (HMAC-подпись в query), а не через Bearer-заголовок:
        // <img src> не может отправить заголовок Authorization. /link по-прежнему требует Bearer.
        var isSignedFileContentPath = path.StartsWith($"{ApiRoutes.Files.Base}/", StringComparison.OrdinalIgnoreCase)
            && !path.EndsWith("/link", StringComparison.OrdinalIgnoreCase);

        var requiresAuth = path.StartsWith(ApiRoutes.Prefix, StringComparison.OrdinalIgnoreCase)
            && !isSignedFileContentPath
            && !AnonymousPaths.Any(p => path.Equals(p, StringComparison.OrdinalIgnoreCase));

        if (!requiresAuth)
        {
            await next(context);
            return;
        }

        var header = context.Request.Headers.Authorization.ToString();
        if (!header.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
        {
            context.Response.StatusCode = StatusCodes.Status401Unauthorized;
            return;
        }

        var token = header["Bearer ".Length..].Trim();
        var principal = await tokenService.ValidateAndParseAsync(token, context.RequestAborted);
        if (principal is null)
        {
            context.Response.StatusCode = StatusCodes.Status401Unauthorized;
            return;
        }

        // Идентичность сотрудника (если токен уже несёт её — см. п. A2.3) кладём в HttpContext.Items,
        // чтобы Server.Auth.HttpContextCurrentUser (реализация Application.Common.ICurrentUser) могла
        // её прочитать ниже по пайплайну без повторного парсинга токена.
        if (principal.UserId is { } userId)
        {
            // Токены живут дольше, чем может жить учётная запись. Не доверяем роли из старого
            // токена: деактивация и смена роли должны вступать в силу немедленно.
            var user = await users.GetByIdAsync(userId, context.RequestAborted);
            if (user is null || !user.IsActive || user.IsArchived)
            {
                context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                return;
            }

            context.Items[HttpContextCurrentUser.UserIdItemKey] = userId;
            context.Items[HttpContextCurrentUser.RoleItemKey] = user.Role;
        }

        await next(context);
    }
}
