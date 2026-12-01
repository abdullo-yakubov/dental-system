using AutoMapper;
using DentalLocal.Application.Common;
using DentalLocal.Domain.Entities;
using DentalLocal.Domain.Enums;
using DentalLocal.Domain.Repositories;
using DentalLocal.Shared.Contracts.Visits;
using MediatR;

namespace DentalLocal.Application.Features.Visits;

/// <summary>Отмена визита без потери истории (п. 17.2 ТЗ) — статус меняется на Cancelled, запись остаётся.</summary>
public sealed record CancelVisitCommand(Guid Id) : ICommand<VisitDto>;

public sealed class CancelVisitCommandHandler(IUnitOfWork unitOfWork, IMapper mapper, INotificationService notifications)
    : IRequestHandler<CancelVisitCommand, Result<VisitDto>>
{
    public async Task<Result<VisitDto>> Handle(CancelVisitCommand request, CancellationToken cancellationToken)
    {
        var visit = await unitOfWork.Visits.GetByIdWithItemsAsync(request.Id, cancellationToken);
        if (visit is null)
            return Result.Failure<VisitDto>(Error.NotFound("Visit.NotFound", "Визит не найден."));

        try
        {
            visit.Cancel();
        }
        catch (Domain.Exceptions.DomainException ex)
        {
            return Result.Failure<VisitDto>(Error.Validation("Visit.CannotCancel", ex.Message));
        }

        await unitOfWork.AuditLogs.AddAsync(
            AuditLog.Create("VISIT_CANCELLED", "Visit", visit.Id, null), cancellationToken);

        await NotifyWaitingListCandidatesAsync(visit, cancellationToken);

        return Result.Success(mapper.Map<VisitDto>(visit));
    }

    /// <summary>Автоподбор кандидатов из листа ожидания на освободившийся слот (см. Agent C, C2.6) —
    /// раньше этот процесс был полностью ручным.</summary>
    private async Task NotifyWaitingListCandidatesAsync(Visit visit, CancellationToken cancellationToken)
    {
        var procedureId = visit.Items.Select(i => (Guid?)i.ProcedureId).FirstOrDefault();

        var candidates = await unitOfWork.WaitingList.GetCandidatesForDateAsync(visit.VisitDate, procedureId, cancellationToken);
        if (candidates.Count == 0)
            return;

        await notifications.NotifyAsync(
            NotificationType.WaitingListCandidate,
            NotificationSeverity.Info,
            "Notif_WaitingListCandidate",
            [candidates.Count.ToString()],
            "Visit",
            visit.Id,
            cancellationToken);
    }
}
