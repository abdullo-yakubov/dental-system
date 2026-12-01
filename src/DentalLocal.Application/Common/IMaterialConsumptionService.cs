namespace DentalLocal.Application.Common;

/// <summary>
/// Порт списания материалов по норме расхода процедуры (см. Agent C, C1.3). Норма расхода задаётся
/// в справочнике процедуры (см. C3.3) — пока справочник норм не готов, реализация может быть
/// no-op/минимальной, но контракт должен быть стабилен для агента B.
///
/// ВАЖНО для реализации: вызывается агентом B внутри уже открытой транзакции сохранения лечения —
/// метод не должен открывать собственную транзакцию и не должен вызывать SaveChangesAsync
/// (только IUnitOfWork.*.AddAsync/изменения через трекер). Ошибка возвращается через Result,
/// чтобы вызывающий код мог откатить всю транзакцию.
/// </summary>
public interface IMaterialConsumptionService
{
    Task<Result> ConsumeForProcedureAsync(
        Guid visitId,
        Guid procedureId,
        int quantity,
        CancellationToken cancellationToken = default);
}
