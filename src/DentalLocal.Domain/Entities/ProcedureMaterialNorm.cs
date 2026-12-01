using DentalLocal.Domain.Common;

namespace DentalLocal.Domain.Entities;

/// <summary>
/// Норма расхода материала на единицу процедуры (см. Agent C, C1.3/C3.3) — используется
/// IMaterialConsumptionService для автоматического списания при сохранении лечения.
/// </summary>
public class ProcedureMaterialNorm : Entity
{
    public Guid ProcedureId { get; private set; }
    public Procedure Procedure { get; private set; } = null!;
    public Guid MaterialId { get; private set; }
    public Material Material { get; private set; } = null!;
    public decimal QuantityPerUnit { get; private set; }

    private ProcedureMaterialNorm()
    {
    }

    public static ProcedureMaterialNorm Create(Guid procedureId, Guid materialId, decimal quantityPerUnit)
    {
        if (quantityPerUnit <= 0)
            throw new ArgumentOutOfRangeException(nameof(quantityPerUnit), "Норма расхода должна быть больше нуля.");

        return new ProcedureMaterialNorm
        {
            ProcedureId = procedureId,
            MaterialId = materialId,
            QuantityPerUnit = quantityPerUnit,
        };
    }

    public void Update(decimal quantityPerUnit)
    {
        if (quantityPerUnit <= 0)
            throw new ArgumentOutOfRangeException(nameof(quantityPerUnit), "Норма расхода должна быть больше нуля.");

        QuantityPerUnit = quantityPerUnit;
        Touch();
    }
}
