using DentalLocal.Application.Common;
using DentalLocal.Domain.Entities;
using DentalLocal.Domain.Enums;
using DentalLocal.Domain.Repositories;
using DentalLocal.Shared.Contracts.Discounts;
using FluentValidation;
using MediatR;

namespace DentalLocal.Application.Features.Discounts;

// ── Queries ──────────────────────────────────────────────────────────────────

public sealed record GetPatientDiscountHistoryQuery(Guid PatientId) : IQuery<IReadOnlyList<DiscountHistoryDto>>;

public sealed class GetPatientDiscountHistoryQueryHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<GetPatientDiscountHistoryQuery, Result<IReadOnlyList<DiscountHistoryDto>>>
{
    public async Task<Result<IReadOnlyList<DiscountHistoryDto>>> Handle(
        GetPatientDiscountHistoryQuery request, CancellationToken cancellationToken)
    {
        var history = await unitOfWork.DiscountHistory.GetByPatientIdAsync(request.PatientId, cancellationToken);
        return Result.Success<IReadOnlyList<DiscountHistoryDto>>(history.Select(ToDto).ToList());
    }

    internal static DiscountHistoryDto ToDto(DiscountHistory d) =>
        new(d.Id, d.PatientId, d.VisitId, d.DiscountType, d.Amount, d.Percent, d.Reason, d.AppliedAt);
}

// ── Commands ─────────────────────────────────────────────────────────────────

/// <summary>
/// Применяет скидку к визиту (Visit.ApplyDiscount — base minus скидка визита = TotalCost, см. промпт 24
/// аудита) и параллельно пишет запись в неизменяемый журнал DiscountHistory. Если VisitId не указан —
/// скидка не на визит (например, зарезервировано под будущую скидку на уровне пациента), тогда пишется
/// только запись в журнал без пересчёта.
/// </summary>
public sealed record ApplyDiscountCommand(
    Guid PatientId,
    Guid? VisitId,
    string DiscountType,
    decimal Amount,
    decimal Percent,
    string? Reason) : ICommand<DiscountHistoryDto>;

public sealed class ApplyDiscountCommandValidator : AbstractValidator<ApplyDiscountCommand>
{
    public ApplyDiscountCommandValidator()
    {
        RuleFor(x => x.PatientId).NotEmpty();
        RuleFor(x => x.DiscountType).NotEmpty().MaximumLength(50).WithMessage("Укажите тип скидки.");
        RuleFor(x => x.Amount).GreaterThanOrEqualTo(0);
        RuleFor(x => x.Percent).InclusiveBetween(0, 100);
        RuleFor(x => x.Reason)
            .NotEmpty()
            .When(x => x.Amount > 0 || x.Percent > 0)
            .WithMessage("Причина скидки обязательна, если скидка больше нуля.");
    }
}

public sealed class ApplyDiscountCommandHandler(IUnitOfWork unitOfWork, ICurrentUser currentUser)
    : IRequestHandler<ApplyDiscountCommand, Result<DiscountHistoryDto>>
{
    /// <summary>Максимальный ручной процент скидки по роли без отдельного согласования (см. Agent C,
    /// C3.2) — первое приближение, как и остальная стартовая матрица прав (см. PermissionPolicy),
    /// подлежит уточнению с клиникой. Admin не ограничен намеренно (последняя инстанция согласования).</summary>
    private static readonly Dictionary<UserRole, decimal> MaxPercentByRole = new()
    {
        [UserRole.Receptionist] = 10,
        [UserRole.Doctor] = 20,
    };

    public async Task<Result<DiscountHistoryDto>> Handle(ApplyDiscountCommand request, CancellationToken cancellationToken)
    {
        var patient = await unitOfWork.Patients.GetByIdAsync(request.PatientId, cancellationToken);
        if (patient is null)
            return Result.Failure<DiscountHistoryDto>(Error.NotFound("Patient.NotFound", "Пациент не найден."));

        if (currentUser.Role is { } role
            && MaxPercentByRole.TryGetValue(role, out var maxPercent)
            && request.Percent > maxPercent)
        {
            return Result.Failure<DiscountHistoryDto>(Error.Forbidden(
                "Discount.ExceedsRoleLimit",
                $"Скидка {request.Percent}% превышает лимит вашей роли ({maxPercent}%). Обратитесь к администратору."));
        }

        DiscountHistory discount;
        try
        {
            if (request.VisitId.HasValue)
            {
                var visit = await unitOfWork.Visits.GetByIdWithItemsAsync(request.VisitId.Value, cancellationToken);
                if (visit is null)
                    return Result.Failure<DiscountHistoryDto>(Error.NotFound("Visit.NotFound", "Визит не найден."));

                visit.ApplyDiscount(request.Percent, request.Reason);
            }

            discount = DiscountHistory.Create(
                request.PatientId, request.VisitId, request.DiscountType, request.Amount, request.Percent, request.Reason);
        }
        catch (ArgumentException ex)
        {
            return Result.Failure<DiscountHistoryDto>(Error.Validation("Discount.InvalidData", ex.Message));
        }
        catch (Domain.Exceptions.DomainException ex)
        {
            return Result.Failure<DiscountHistoryDto>(Error.Validation("Discount.InvalidData", ex.Message));
        }

        await unitOfWork.DiscountHistory.AddAsync(discount, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        await unitOfWork.AuditLogs.AddAsync(
            AuditLog.Create("DISCOUNT_APPLIED", "DiscountHistory", discount.Id, $"PatientId: {request.PatientId}"), cancellationToken);

        return Result.Success(GetPatientDiscountHistoryQueryHandler.ToDto(discount));
    }
}
