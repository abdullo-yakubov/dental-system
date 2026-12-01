using DentalLocal.Application.Common;

namespace DentalLocal.Application.Tests.TestSupport;

/// <summary>
/// Фейк IMaterialConsumptionService (контракт агента C) для тестов SaveToothTreatmentCommand —
/// см. ADR 010, доработка №2. По умолчанию всегда успешен; ShouldFail переключает сценарий отказа
/// склада, чтобы проверить откат транзакции сохранения лечения.
/// </summary>
public sealed class FakeMaterialConsumptionService : IMaterialConsumptionService
{
    public bool ShouldFail { get; set; }
    public int CallCount { get; private set; }

    public Task<Result> ConsumeForProcedureAsync(
        Guid visitId, Guid procedureId, int quantity, CancellationToken cancellationToken = default)
    {
        CallCount++;
        return Task.FromResult(ShouldFail
            ? Result.Failure(Error.Validation("Material.OutOfStock", "На складе недостаточно материала."))
            : Result.Success());
    }
}
