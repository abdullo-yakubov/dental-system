using DentalLocal.Application.Features.Notifications;
using DentalLocal.Server.Common;
using DentalLocal.Shared.Common;
using MediatR;

namespace DentalLocal.Server.Endpoints;

public static class NotificationsEndpoints
{
    public static void MapNotificationsEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup(ApiRoutes.Notifications.Base).WithTags("Notifications");

        // GET /api/v1/notifications?since=2026-08-02T10:00:00Z — опрашивается клиентом раз в 60с (C1.2).
        group.MapGet("", async (DateTimeOffset? since, ISender sender, CancellationToken ct) =>
        {
            var result = await sender.Send(new GetNotificationsFeedQuery(since), ct);
            return result.ToApiResult();
        });

        group.MapPost("/{id:guid}/read", async (Guid id, ISender sender, CancellationToken ct) =>
        {
            var result = await sender.Send(new MarkNotificationReadCommand(id), ct);
            return result.ToApiResult();
        });

        group.MapPost("/read-all", async (ISender sender, CancellationToken ct) =>
        {
            var result = await sender.Send(new MarkAllNotificationsReadCommand(), ct);
            return result.ToApiResult();
        });
    }
}
