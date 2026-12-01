using DentalLocal.Application.Common;
using DentalLocal.Domain.Repositories;
using DentalLocal.Shared.Common;
using DentalLocal.Shared.Contracts.Settings;
using MediatR;

namespace DentalLocal.Application.Features.Settings;

// Admin-only (см. п. A2.5 плана аудита безопасности) — журнал действий может раскрывать чужие
// операции с пациентами и финансами, ресепшн/врач его не открывают.
public sealed record GetAuditLogsQuery(int? Page, int? PageSize) : IQuery<PagedResult<AuditLogDto>>, IAuthorizedRequest
{
    public Permission RequiredPermission => Permission.ManageSettingsAndBackups;
}

public sealed class GetAuditLogsQueryHandler(IUnitOfWork unitOfWork) : IRequestHandler<GetAuditLogsQuery, Result<PagedResult<AuditLogDto>>>
{
    public async Task<Result<PagedResult<AuditLogDto>>> Handle(GetAuditLogsQuery request, CancellationToken cancellationToken)
    {
        var page = PaginationDefaults.NormalizePage(request.Page);
        var pageSize = PaginationDefaults.NormalizePageSize(request.PageSize);

        var (items, totalCount) = await unitOfWork.AuditLogs.SearchAsync(page, pageSize, cancellationToken);

        // Персонализированный аудит (см. п. A2.6): UserId проставлен централизованно в
        // DentalDbContext.SaveChangesAsync — здесь только резолвим ФИО для отображения.
        var userIds = items.Where(x => x.UserId is not null).Select(x => x.UserId!.Value).ToHashSet();
        var namesById = userIds.Count == 0
            ? new Dictionary<Guid, string>()
            : (await unitOfWork.Users.GetAllAsync(cancellationToken))
                .Where(u => userIds.Contains(u.Id))
                .ToDictionary(u => u.Id, u => u.FullName);

        var dtoItems = items
            .Select(x => new AuditLogDto(
                x.Id, x.OccurredAt, x.Action, x.Entity, x.EntityId, x.DetailsJson,
                x.UserId, x.UserId is { } uid ? namesById.GetValueOrDefault(uid) : null))
            .ToList();

        return PagedResult<AuditLogDto>.Create(dtoItems, totalCount, page, pageSize);
    }
}
