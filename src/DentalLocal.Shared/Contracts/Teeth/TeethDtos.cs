using DentalLocal.Shared.Enums;

namespace DentalLocal.Shared.Contracts.Teeth;

public sealed record ToothStateDto(
    Guid Id,
    Guid PatientId,
    short ToothNumber,
    ToothStateType State,
    DateTimeOffset UpdatedAt);

public sealed record ToothStateHistoryDto(
    Guid Id,
    short ToothNumber,
    ToothStateType OldState,
    ToothStateType NewState,
    DateTimeOffset ChangedAt,
    Guid? VisitId,
    string? Comment);

public sealed record ToothSurfaceStateDto(
    short ToothNumber,
    string SurfaceCode,
    ToothStateType Status);

public sealed record OdontogramDto(
    Guid PatientId,
    IReadOnlyList<ToothStateDto> Teeth,
    IReadOnlyList<ToothStateHistoryDto> RecentHistory,
    IReadOnlyList<ToothSurfaceStateDto> SurfaceStates);

public sealed record UpdateToothRequest(
    short ToothNumber,
    ToothStateType NewState,
    Guid? VisitId,
    string? Comment);

public sealed record ToothSurfaceHistoryDto(
    Guid Id,
    short ToothNumber,
    string SurfaceCode,
    ToothStateType Status,
    string? Diagnosis,
    string? Icd10Code,
    string? Icd11Code,
    Guid? VisitId,
    DateTimeOffset ChangedAt,
    string? DoctorComment);

/// <summary>
/// Мультивыбор поверхностей одного зуба (ADR 010, доработка №1): <see cref="SurfaceCodes"/> сохраняются
/// одним вызовом/одной транзакцией — по одной записи <c>ToothSurfaceHistory</c> на каждую поверхность,
/// т.к. история и так устроена как append-only лог per-поверхность (нужно для таймлайна и "последнее
/// состояние поверхности X").
/// </summary>
public sealed record AddToothSurfaceRecordRequest(
    IReadOnlyList<string> SurfaceCodes,
    ToothStateType Status,
    string? Diagnosis,
    string? Icd10Code,
    string? Icd11Code,
    Guid? VisitId,
    string? DoctorComment);

/// <summary>Единая хронологическая запись для ленты истории зуба (объединяет ToothStateHistory и ToothSurfaceHistory).</summary>
public sealed record ToothTimelineEntryDto(
    short ToothNumber,
    string? SurfaceCode,
    ToothStateType Status,
    string? Diagnosis,
    string? Icd10Code,
    string? Icd11Code,
    Guid? VisitId,
    DateTimeOffset ChangedAt,
    string? Comment,
    Guid? RecordId = null,
    string? ProcedureName = null,
    bool IsDeleted = false);

/// <summary>
/// Запрос на сохранение лечения зуба одной транзакцией: диагноз/статус по набору поверхностей +
/// выполненная процедура (попадает в счёт визита) + списание материалов по норме (см. ADR 010,
/// доработка №2). <see cref="ProcedureId"/> обязателен — команда всегда закрывает лечение выполненной
/// процедурой из прайса, в отличие от <see cref="AddToothSurfaceRecordRequest"/>, который остаётся для
/// случаев "поменять статус/диагноз без процедуры" (например, фиксация осмотра).
/// </summary>
public sealed record SaveToothTreatmentRequest(
    Guid VisitId,
    IReadOnlyList<string> SurfaceCodes,
    ToothStateType Status,
    string? Diagnosis,
    string? Icd10Code,
    string? Icd11Code,
    string? DoctorComment,
    Guid ProcedureId,
    int Quantity,
    decimal? PriceOverride,
    Guid? TreatmentPlanItemId);

public sealed record SaveToothTreatmentResultDto(
    IReadOnlyList<ToothSurfaceHistoryDto> SurfaceRecords,
    Guid TreatmentItemId,
    decimal VisitTotalCost);
