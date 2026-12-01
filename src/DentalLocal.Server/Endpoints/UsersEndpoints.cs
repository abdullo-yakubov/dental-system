using DentalLocal.Application.Features.Users;
using DentalLocal.Server.Common;
using DentalLocal.Shared.Common;
using DentalLocal.Shared.Contracts.Auth;
using MediatR;

namespace DentalLocal.Server.Endpoints;

/// <summary>Управление сотрудниками (Admin-only — проверяется AuthorizationBehavior по каждой
/// команде, см. п. A2.5 плана аудита безопасности), а не просмотр плиток для входа (см. AuthEndpoints).</summary>
public static class UsersEndpoints
{
    public static void MapUsersEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup(ApiRoutes.Users.Base).WithTags("Users");

        group.MapGet(string.Empty, async (ISender sender, CancellationToken ct) =>
        {
            var result = await sender.Send(new GetAllUsersQuery(), ct);
            return result.ToApiResult();
        });

        group.MapPost(string.Empty, async (CreateUserRequest request, ISender sender, CancellationToken ct) =>
        {
            var result = await sender.Send(new CreateUserCommand(request.FullName, (DentalLocal.Domain.Enums.UserRole)(int)request.Role, request.InitialPin), ct);
            return result.ToApiResult();
        });

        group.MapPost("/{id:guid}/active", async (Guid id, SetUserActiveRequest request, ISender sender, CancellationToken ct) =>
        {
            var result = await sender.Send(new SetUserActiveCommand(id, request.IsActive), ct);
            return result.ToApiResult();
        });

        group.MapPost("/{id:guid}/reset-pin", async (Guid id, ResetUserPinRequest request, ISender sender, CancellationToken ct) =>
        {
            var result = await sender.Send(new ResetUserPinCommand(id, request.NewPin), ct);
            return result.ToApiResult();
        });
    }
}
