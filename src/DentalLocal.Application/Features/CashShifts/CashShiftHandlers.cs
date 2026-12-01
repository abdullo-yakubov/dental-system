using DentalLocal.Application.Common;
using DentalLocal.Domain.Entities;
using DentalLocal.Domain.Enums;
using DentalLocal.Domain.Repositories;
using DentalLocal.Shared.Common;
using DentalLocal.Shared.Contracts.CashShifts;
using FluentValidation;
using MediatR;

namespace DentalLocal.Application.Features.CashShifts;

// ── Commands ─────────────────────────────────────────────────────────────────

public sealed record OpenCashShiftCommand(decimal OpeningCashAmount) : ICommand<CashShiftDto>;

public sealed class OpenCashShiftCommandValidator : AbstractValidator<OpenCashShiftCommand>
{
    public OpenCashShiftCommandValidator()
    {
        RuleFor(x => x.OpeningCashAmount).GreaterThanOrEqualTo(0);
    }
}

public sealed class OpenCashShiftCommandHandler(IUnitOfWork unitOfWork, ICurrentUser currentUser)
    : IRequestHandler<OpenCashShiftCommand, Result<CashShiftDto>>
{
    public async Task<Result<CashShiftDto>> Handle(OpenCashShiftCommand request, CancellationToken cancellationToken)
    {
        var existingOpenShift = await unitOfWork.CashShifts.GetOpenShiftAsync(cancellationToken);
        if (existingOpenShift is not null)
            return Result.Failure<CashShiftDto>(Error.Conflict(
                "CashShift.AlreadyOpen", "Уже есть открытая кассовая смена — сначала закройте её."));

        var openedByName = await ResolveCurrentUserNameAsync(unitOfWork, currentUser, cancellationToken);

        CashShift shift;
        try
        {
            shift = CashShift.Open(currentUser.UserId, openedByName, request.OpeningCashAmount);
        }
        catch (ArgumentException ex)
        {
            return Result.Failure<CashShiftDto>(Error.Validation("CashShift.InvalidData", ex.Message));
        }

        await unitOfWork.CashShifts.AddAsync(shift, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        await unitOfWork.AuditLogs.AddAsync(
            AuditLog.Create("CASH_SHIFT_OPENED", "CashShift", shift.Id, $"Opening: {shift.OpeningCashAmount}"), cancellationToken);

        return Result.Success(ToDto(shift));
    }

    internal static async Task<string> ResolveCurrentUserNameAsync(
        IUnitOfWork unitOfWork, ICurrentUser currentUser, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is not { } userId)
            return "Станционный доступ";

        var user = await unitOfWork.Users.GetByIdAsync(userId, cancellationToken);
        return user?.FullName ?? "Станционный доступ";
    }

    internal static CashShiftDto ToDto(CashShift shift) => new(
        shift.Id,
        shift.OpenedByName,
        shift.OpenedAt,
        shift.OpeningCashAmount,
        shift.ClosedByName,
        shift.ClosedAt,
        shift.ClosingCashAmount,
        shift.Notes,
        shift.IsClosed);
}

// ---------------------------------------------------------------------------

public sealed record CloseCashShiftCommand(Guid ShiftId, decimal ClosingCashAmount, string? Notes) : ICommand<CashShiftReportDto>;

public sealed class CloseCashShiftCommandValidator : AbstractValidator<CloseCashShiftCommand>
{
    public CloseCashShiftCommandValidator()
    {
        RuleFor(x => x.ShiftId).NotEmpty();
        RuleFor(x => x.ClosingCashAmount).GreaterThanOrEqualTo(0);
    }
}

public sealed class CloseCashShiftCommandHandler(IUnitOfWork unitOfWork, ICurrentUser currentUser)
    : IRequestHandler<CloseCashShiftCommand, Result<CashShiftReportDto>>
{
    public async Task<Result<CashShiftReportDto>> Handle(CloseCashShiftCommand request, CancellationToken cancellationToken)
    {
        var shift = await unitOfWork.CashShifts.GetByIdAsync(request.ShiftId, cancellationToken);
        if (shift is null)
            return Result.Failure<CashShiftReportDto>(Error.NotFound("CashShift.NotFound", "Кассовая смена не найдена."));

        var closedByName = await OpenCashShiftCommandHandler.ResolveCurrentUserNameAsync(unitOfWork, currentUser, cancellationToken);

        try
        {
            shift.Close(currentUser.UserId, closedByName, request.ClosingCashAmount, request.Notes);
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException)
        {
            return Result.Failure<CashShiftReportDto>(Error.Validation("CashShift.CannotClose", ex.Message));
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        await unitOfWork.AuditLogs.AddAsync(
            AuditLog.Create("CASH_SHIFT_CLOSED", "CashShift", shift.Id, $"Closing: {shift.ClosingCashAmount}"), cancellationToken);

        var report = await CashShiftReportBuilder.BuildAsync(unitOfWork, shift, cancellationToken);
        return Result.Success(report);
    }
}

// ── Queries ──────────────────────────────────────────────────────────────────

public sealed record GetOpenCashShiftQuery : IQuery<CashShiftDto?>;

public sealed class GetOpenCashShiftQueryHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<GetOpenCashShiftQuery, Result<CashShiftDto?>>
{
    public async Task<Result<CashShiftDto?>> Handle(GetOpenCashShiftQuery request, CancellationToken cancellationToken)
    {
        var shift = await unitOfWork.CashShifts.GetOpenShiftAsync(cancellationToken);
        return Result.Success(shift is null ? null : OpenCashShiftCommandHandler.ToDto(shift));
    }
}

// ---------------------------------------------------------------------------

public sealed record GetCashShiftReportQuery(Guid ShiftId) : IQuery<CashShiftReportDto>;

public sealed class GetCashShiftReportQueryHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<GetCashShiftReportQuery, Result<CashShiftReportDto>>
{
    public async Task<Result<CashShiftReportDto>> Handle(GetCashShiftReportQuery request, CancellationToken cancellationToken)
    {
        var shift = await unitOfWork.CashShifts.GetByIdAsync(request.ShiftId, cancellationToken);
        if (shift is null)
            return Result.Failure<CashShiftReportDto>(Error.NotFound("CashShift.NotFound", "Кассовая смена не найдена."));

        var report = await CashShiftReportBuilder.BuildAsync(unitOfWork, shift, cancellationToken);
        return Result.Success(report);
    }
}

// ---------------------------------------------------------------------------

public sealed record SearchCashShiftsQuery(int Page = 1, int PageSize = 20) : IQuery<PagedResult<CashShiftDto>>;

public sealed class SearchCashShiftsQueryHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<SearchCashShiftsQuery, Result<PagedResult<CashShiftDto>>>
{
    public async Task<Result<PagedResult<CashShiftDto>>> Handle(SearchCashShiftsQuery request, CancellationToken cancellationToken)
    {
        var (items, totalCount) = await unitOfWork.CashShifts.SearchAsync(request.Page, request.PageSize, cancellationToken);
        var dtos = items.Select(OpenCashShiftCommandHandler.ToDto).ToList();
        return Result.Success(PagedResult<CashShiftDto>.Create(dtos, totalCount, request.Page, request.PageSize));
    }
}

// ── Shared report builder ───────────────────────────────────────────────────

internal static class CashShiftReportBuilder
{
    public static async Task<CashShiftReportDto> BuildAsync(IUnitOfWork unitOfWork, CashShift shift, CancellationToken cancellationToken)
    {
        var to = shift.ClosedAt ?? DateTimeOffset.UtcNow;
        var payments = await unitOfWork.Payments.GetByDateRangeAsync(shift.OpenedAt, to, cancellationToken);

        var totals = payments
            .GroupBy(p => p.Method)
            .Select(g => new CashShiftMethodTotalDto(
                (Shared.Enums.PaymentMethod)(short)g.Key,
                g.Where(p => p.ReversalOfPaymentId is null).Sum(p => p.Amount),
                g.Where(p => p.ReversalOfPaymentId is not null).Sum(p => p.Amount)))
            .OrderBy(t => t.Method)
            .ToList();

        var cashTotal = totals.FirstOrDefault(t => t.Method == Shared.Enums.PaymentMethod.Cash);
        var expectedCash = shift.OpeningCashAmount + (cashTotal?.Income ?? 0) - (cashTotal?.Returns ?? 0);
        var difference = shift.ClosingCashAmount.HasValue ? shift.ClosingCashAmount.Value - expectedCash : (decimal?)null;

        return new CashShiftReportDto(OpenCashShiftCommandHandler.ToDto(shift), totals, expectedCash, difference);
    }
}
