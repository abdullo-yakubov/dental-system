using DentalLocal.Shared.Enums;

namespace DentalLocal.Shared.Contracts.CashShifts;

public sealed record CashShiftDto(
    Guid Id,
    string OpenedByName,
    DateTimeOffset OpenedAt,
    decimal OpeningCashAmount,
    string? ClosedByName,
    DateTimeOffset? ClosedAt,
    decimal? ClosingCashAmount,
    string? Notes,
    bool IsClosed);

public sealed record CashShiftMethodTotalDto(PaymentMethod Method, decimal Income, decimal Returns);

/// <summary>Отчёт за смену (см. Agent C, C3.1) — разбивка прихода/возврата по методам оплаты
/// плюс сверка наличности: ожидаемая сумма в кассе против фактически пересчитанной при закрытии.</summary>
public sealed record CashShiftReportDto(
    CashShiftDto Shift,
    IReadOnlyList<CashShiftMethodTotalDto> Totals,
    decimal ExpectedCashAmount,
    decimal? CashDifference);

public sealed record OpenCashShiftRequest(decimal OpeningCashAmount);

public sealed record CloseCashShiftRequest(decimal ClosingCashAmount, string? Notes);
