using DentalLocal.Domain.Common;

namespace DentalLocal.Domain.Entities;

/// <summary>
/// Кассовая смена (см. Agent C, C3.1) — открытие/закрытие, отчёт за смену по методам оплаты.
/// Кто открыл/закрыл — снимок ФИО на момент операции (не только UserId), чтобы отчёт оставался
/// читаемым, даже если сотрудник впоследствии архивирован.
/// </summary>
public class CashShift : Entity
{
    public Guid? OpenedByUserId { get; private set; }
    public string OpenedByName { get; private set; } = null!;
    public DateTimeOffset OpenedAt { get; private set; }
    public decimal OpeningCashAmount { get; private set; }

    public Guid? ClosedByUserId { get; private set; }
    public string? ClosedByName { get; private set; }
    public DateTimeOffset? ClosedAt { get; private set; }

    /// <summary>Фактически пересчитанная наличность в кассе на закрытии — для сверки с ожидаемой
    /// суммой (OpeningCashAmount + наличная выручка за смену по отчёту).</summary>
    public decimal? ClosingCashAmount { get; private set; }

    public string? Notes { get; private set; }

    public bool IsClosed => ClosedAt.HasValue;

    private CashShift()
    {
    }

    public static CashShift Open(Guid? openedByUserId, string openedByName, decimal openingCashAmount)
    {
        if (string.IsNullOrWhiteSpace(openedByName))
            throw new ArgumentException("Имя открывшего смену сотрудника обязательно.", nameof(openedByName));

        if (openingCashAmount < 0)
            throw new ArgumentOutOfRangeException(nameof(openingCashAmount), "Начальная сумма в кассе не может быть отрицательной.");

        return new CashShift
        {
            OpenedByUserId = openedByUserId,
            OpenedByName = openedByName.Trim(),
            OpenedAt = DateTimeOffset.UtcNow,
            OpeningCashAmount = openingCashAmount,
        };
    }

    public void Close(Guid? closedByUserId, string closedByName, decimal closingCashAmount, string? notes)
    {
        if (IsClosed)
            throw new InvalidOperationException("Смена уже закрыта.");

        if (string.IsNullOrWhiteSpace(closedByName))
            throw new ArgumentException("Имя закрывшего смену сотрудника обязательно.", nameof(closedByName));

        if (closingCashAmount < 0)
            throw new ArgumentOutOfRangeException(nameof(closingCashAmount), "Итоговая сумма в кассе не может быть отрицательной.");

        ClosedByUserId = closedByUserId;
        ClosedByName = closedByName.Trim();
        ClosedAt = DateTimeOffset.UtcNow;
        ClosingCashAmount = closingCashAmount;
        Notes = notes;
        Touch();
    }
}
