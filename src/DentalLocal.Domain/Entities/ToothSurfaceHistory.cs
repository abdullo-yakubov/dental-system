using DentalLocal.Domain.Common;
using DentalLocal.Domain.Enums;

namespace DentalLocal.Domain.Entities;

/// <summary>Неудаляемая история изменений по конкретной поверхности зуба (см. п. 4.6 ТЗ).</summary>
public class ToothSurfaceHistory : Entity, IImmutableRecord
{
    public Guid ToothId { get; private set; }
    public ToothState Tooth { get; private set; } = null!;
    public string SurfaceCode { get; private set; } = null!;
    public ToothStateType Status { get; private set; }
    public string? Diagnosis { get; private set; }
    public string? Icd10Code { get; private set; }
    public string? Icd11Code { get; private set; }
    public Guid? VisitId { get; private set; }

    /// <summary>Процедура из прайса, которой закрыта эта запись лечения (ADR 010, доработка №2) —
    /// null для записей, где менялся только диагноз/статус без выполненной процедуры.</summary>
    public Guid? ProcedureId { get; private set; }
    public Procedure? Procedure { get; private set; }

    /// <summary>Позиция плана лечения, которую закрывает эта запись (план vs факт, ADR 010, доработка №4).</summary>
    public Guid? TreatmentPlanItemId { get; private set; }
    public TreatmentPlanItem? TreatmentPlanItem { get; private set; }

    public DateTimeOffset ChangedAt { get; private set; }
    public string? DoctorComment { get; private set; }

    /// <summary>Soft delete (CT-9, брифа агента B): запись — источник правды и физически не удаляется
    /// (<see cref="IImmutableRecord"/>), но врач может пометить ошибочную запись отменённой — она
    /// пропадает из "текущего" среза одонтограммы, но остаётся в таймлайне и восстановима.</summary>
    public bool IsDeleted { get; private set; }
    public DateTimeOffset? DeletedAt { get; private set; }

    /// <summary>Concurrency token, отображается на системную колонку Postgres "xmin" (см. ToothSurfaceHistoryConfiguration).</summary>
    public uint Version { get; private set; }

    private ToothSurfaceHistory()
    {
    }

    public static ToothSurfaceHistory Create(
        Guid toothId,
        string surfaceCode,
        ToothStateType status,
        string? diagnosis,
        string? icd10Code,
        string? icd11Code,
        Guid? visitId,
        string? doctorComment,
        Guid? procedureId = null,
        Guid? treatmentPlanItemId = null)
    {
        return new ToothSurfaceHistory
        {
            ToothId = toothId,
            SurfaceCode = surfaceCode,
            Status = status,
            Diagnosis = diagnosis,
            Icd10Code = icd10Code,
            Icd11Code = icd11Code,
            VisitId = visitId,
            DoctorComment = doctorComment,
            ProcedureId = procedureId,
            TreatmentPlanItemId = treatmentPlanItemId,
            ChangedAt = DateTimeOffset.UtcNow,
        };
    }

    public void MarkDeleted()
    {
        if (IsDeleted)
            throw new InvalidOperationException("Запись уже отменена.");

        IsDeleted = true;
        DeletedAt = DateTimeOffset.UtcNow;
        Touch();
    }

    public void Restore()
    {
        if (!IsDeleted)
            throw new InvalidOperationException("Запись не отменена — восстанавливать нечего.");

        IsDeleted = false;
        DeletedAt = null;
        Touch();
    }
}
