using DentalLocal.Application.Common;
using DentalLocal.Domain.Entities;
using DentalLocal.Domain.Repositories;

namespace DentalLocal.Infrastructure.Services;

public class MaterialConsumptionService(IUnitOfWork unitOfWork) : IMaterialConsumptionService
{
    public async Task<Result> ConsumeForProcedureAsync(
        Guid visitId,
        Guid procedureId,
        int quantity,
        CancellationToken cancellationToken = default)
    {
        if (quantity <= 0)
            return Result.Failure(Error.Validation("MaterialConsumption.InvalidQuantity", "Количество должно быть больше нуля."));

        var norms = await unitOfWork.ProcedureMaterialNorms.GetByProcedureIdAsync(procedureId, cancellationToken);
        if (norms.Count == 0)
            return Result.Success();

        foreach (var norm in norms)
        {
            var material = await unitOfWork.Materials.GetByIdAsync(norm.MaterialId, cancellationToken);
            if (material is null)
                return Result.Failure(Error.NotFound("MaterialConsumption.MaterialNotFound", "Материал по норме расхода не найден."));

            var quantityToDeduct = norm.QuantityPerUnit * quantity;

            try
            {
                // Уход в минус не блокируется намеренно (см. Material.DeductForUsage) — это
                // предупреждение для склада, а не повод откатывать уже проведённое лечение.
                material.DeductForUsage(quantityToDeduct);
            }
            catch (ArgumentOutOfRangeException ex)
            {
                return Result.Failure(Error.Validation("MaterialConsumption.InvalidData", ex.Message));
            }

            var usage = MaterialUsage.Create(visitId, norm.MaterialId, quantityToDeduct, material.PricePerUnit);
            await unitOfWork.MaterialUsages.AddAsync(usage, cancellationToken);
        }

        return Result.Success();
    }
}
