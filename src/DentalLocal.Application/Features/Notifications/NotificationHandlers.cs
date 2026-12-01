using AutoMapper;
using DentalLocal.Application.Common;
using DentalLocal.Domain.Repositories;
using DentalLocal.Shared.Contracts.Notifications;
using MediatR;

namespace DentalLocal.Application.Features.Notifications;

// ── Queries ──────────────────────────────────────────────────────────────────

/// <summary>Опрашивается клиентом раз в 60с (см. C1.2) — since=null возвращает всю ленту непрочитанных
/// + последние прочитанные не запрашиваются, чтобы не разрастаться: since фильтрует по CreatedAt.</summary>
public sealed record GetNotificationsFeedQuery(DateTimeOffset? Since) : IQuery<NotificationsFeedDto>;

public sealed class GetNotificationsFeedQueryHandler(IUnitOfWork unitOfWork, IMapper mapper)
    : IRequestHandler<GetNotificationsFeedQuery, Result<NotificationsFeedDto>>
{
    public async Task<Result<NotificationsFeedDto>> Handle(GetNotificationsFeedQuery request, CancellationToken cancellationToken)
    {
        var since = request.Since ?? DateTimeOffset.UtcNow.AddDays(-7);

        var notifications = await unitOfWork.Notifications.GetSinceAsync(since, cancellationToken);
        var unreadCount = await unitOfWork.Notifications.GetUnreadCountAsync(cancellationToken);

        var dto = new NotificationsFeedDto(
            mapper.Map<IReadOnlyList<NotificationDto>>(notifications),
            unreadCount,
            DateTimeOffset.UtcNow);

        return Result.Success(dto);
    }
}

// ── Commands ─────────────────────────────────────────────────────────────────

public sealed record MarkNotificationReadCommand(Guid Id) : ICommand;

public sealed class MarkNotificationReadCommandHandler(IUnitOfWork unitOfWork) : IRequestHandler<MarkNotificationReadCommand, Result>
{
    public async Task<Result> Handle(MarkNotificationReadCommand request, CancellationToken cancellationToken)
    {
        var notification = await unitOfWork.Notifications.GetByIdAsync(request.Id, cancellationToken);
        if (notification is null)
            return Result.Failure(Error.NotFound("Notification.NotFound", "Уведомление не найдено."));

        notification.MarkAsRead();
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}

// ---------------------------------------------------------------------------

public sealed record MarkAllNotificationsReadCommand : ICommand;

public sealed class MarkAllNotificationsReadCommandHandler(IUnitOfWork unitOfWork) : IRequestHandler<MarkAllNotificationsReadCommand, Result>
{
    public async Task<Result> Handle(MarkAllNotificationsReadCommand request, CancellationToken cancellationToken)
    {
        await unitOfWork.Notifications.MarkAllAsReadAsync(cancellationToken);
        return Result.Success();
    }
}
