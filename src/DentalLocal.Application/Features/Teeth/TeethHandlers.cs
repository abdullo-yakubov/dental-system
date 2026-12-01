using AutoMapper;
using DentalLocal.Application.Common;
using DentalLocal.Domain.Entities;
using DentalLocal.Domain.Enums;
using DentalLocal.Domain.Repositories;
using DentalLocal.Shared.Common;
using DentalLocal.Shared.Contracts.Teeth;
using DentalLocal.Shared.Enums;
using FluentValidation;
using MediatR;

namespace DentalLocal.Application.Features.Teeth;

// ── Queries ──────────────────────────────────────────────────────────────────

public sealed record GetPatientOdontogramQuery(Guid PatientId) : IQuery<OdontogramDto>;

public sealed class GetPatientOdontogramQueryHandler(IUnitOfWork unitOfWork, IMapper mapper)
    : IRequestHandler<GetPatientOdontogramQuery, Result<OdontogramDto>>
{
    public async Task<Result<OdontogramDto>> Handle(
        GetPatientOdontogramQuery request, CancellationToken cancellationToken)
    {
        var patient = await unitOfWork.Patients.GetByIdAsync(request.PatientId, cancellationToken);
        if (patient is null)
            return Result.Failure<OdontogramDto>(Error.NotFound("Patient.NotFound", "Пациент не найден."));

        var teeth = await unitOfWork.ToothStates.GetByPatientIdAsync(request.PatientId, cancellationToken);
        var history = await unitOfWork.ToothStateHistory.GetByPatientIdAsync(request.PatientId, cancellationToken);
        var surfaceHistory = await unitOfWork.ToothSurfaceHistory.GetByPatientIdAsync(request.PatientId, cancellationToken);

        var recentHistory = history.OrderByDescending(h => h.ChangedAt).Take(20).ToList();

        var toothNumberById = teeth.ToDictionary(t => t.Id, t => t.ToothNumber);
        var surfaceStates = surfaceHistory
            // Отменённые (soft-deleted) записи не участвуют в "текущем" срезе одонтограммы (CT-9) —
            // но остаются в БД и в таймлайне зуба, восстановимы.
            .Where(h => !h.IsDeleted)
            .GroupBy(h => (h.ToothId, h.SurfaceCode))
            .Select(g => g.OrderByDescending(h => h.ChangedAt).First())
            .Where(h => toothNumberById.ContainsKey(h.ToothId))
            .Select(h => new ToothSurfaceStateDto(toothNumberById[h.ToothId], h.SurfaceCode, (Shared.Enums.ToothStateType)(short)h.Status))
            .ToList();

        return Result.Success(new OdontogramDto(
            request.PatientId,
            mapper.Map<IReadOnlyList<ToothStateDto>>(teeth),
            mapper.Map<IReadOnlyList<ToothStateHistoryDto>>(recentHistory),
            surfaceStates));
    }
}

// ---------------------------------------------------------------------------

public sealed record GetSurfaceHistoryQuery(Guid PatientId, short ToothNumber)
    : IQuery<IReadOnlyList<ToothTimelineEntryDto>>;

public sealed class GetSurfaceHistoryQueryHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<GetSurfaceHistoryQuery, Result<IReadOnlyList<ToothTimelineEntryDto>>>
{
    public async Task<Result<IReadOnlyList<ToothTimelineEntryDto>>> Handle(
        GetSurfaceHistoryQuery request, CancellationToken cancellationToken)
    {
        var tooth = await unitOfWork.ToothStates.GetAsync(request.PatientId, request.ToothNumber, cancellationToken);

        var toothHistory = await unitOfWork.ToothStateHistory.GetByToothAsync(
            request.PatientId, request.ToothNumber, cancellationToken);

        var entries = toothHistory
            .Select(h => new ToothTimelineEntryDto(
                h.ToothNumber, null, (Shared.Enums.ToothStateType)(short)h.NewState, null, null, null,
                h.VisitId, h.ChangedAt, h.Comment))
            .ToList();

        if (tooth is not null)
        {
            var surfaceHistory = await unitOfWork.ToothSurfaceHistory.GetByToothIdAsync(tooth.Id, cancellationToken);

            // Название процедуры — для CT-7 (таймлайн показывает процедуру, не только ProcedureId).
            var procedureIds = surfaceHistory.Where(h => h.ProcedureId.HasValue).Select(h => h.ProcedureId!.Value).Distinct().ToList();
            var procedureNames = new Dictionary<Guid, string>();
            foreach (var procedureId in procedureIds)
            {
                var procedure = await unitOfWork.Procedures.GetByIdAsync(procedureId, cancellationToken);
                if (procedure is not null)
                    procedureNames[procedureId] = procedure.Name;
            }

            entries.AddRange(surfaceHistory.Select(h => new ToothTimelineEntryDto(
                request.ToothNumber, h.SurfaceCode, (Shared.Enums.ToothStateType)(short)h.Status, h.Diagnosis,
                h.Icd10Code, h.Icd11Code, h.VisitId, h.ChangedAt, h.DoctorComment,
                h.Id,
                h.ProcedureId.HasValue && procedureNames.TryGetValue(h.ProcedureId.Value, out var name) ? name : null,
                h.IsDeleted)));
        }

        return Result.Success<IReadOnlyList<ToothTimelineEntryDto>>(
            entries.OrderByDescending(e => e.ChangedAt).ToList());
    }
}

// ---------------------------------------------------------------------------

public sealed record GetToothHistoryQuery(Guid PatientId, short ToothNumber)
    : IQuery<IReadOnlyList<ToothStateHistoryDto>>;

public sealed class GetToothHistoryQueryHandler(IUnitOfWork unitOfWork, IMapper mapper)
    : IRequestHandler<GetToothHistoryQuery, Result<IReadOnlyList<ToothStateHistoryDto>>>
{
    public async Task<Result<IReadOnlyList<ToothStateHistoryDto>>> Handle(
        GetToothHistoryQuery request, CancellationToken cancellationToken)
    {
        var history = await unitOfWork.ToothStateHistory.GetByToothAsync(
            request.PatientId, request.ToothNumber, cancellationToken);

        return Result.Success(mapper.Map<IReadOnlyList<ToothStateHistoryDto>>(history));
    }
}

// ── Commands ─────────────────────────────────────────────────────────────────

public sealed record UpdateToothStatusCommand(
    Guid PatientId,
    short ToothNumber,
    Shared.Enums.ToothStateType NewState,
    Guid? VisitId,
    string? Comment) : ICommand<ToothStateDto>;

public sealed class UpdateToothStatusCommandValidator : AbstractValidator<UpdateToothStatusCommand>
{
    public UpdateToothStatusCommandValidator()
    {
        RuleFor(x => x.PatientId).NotEmpty();
        RuleFor(x => x.ToothNumber).Must(n => DentalConstants.AllToothNumbers.Contains(n))
            .WithMessage("Некорректный номер зуба по FDI.");
    }
}

public sealed class UpdateToothStatusCommandHandler(IUnitOfWork unitOfWork, IMapper mapper)
    : IRequestHandler<UpdateToothStatusCommand, Result<ToothStateDto>>
{
    public async Task<Result<ToothStateDto>> Handle(
        UpdateToothStatusCommand request, CancellationToken cancellationToken)
    {
        var patient = await unitOfWork.Patients.GetByIdAsync(request.PatientId, cancellationToken);
        if (patient is null)
            return Result.Failure<ToothStateDto>(Error.NotFound("Patient.NotFound", "Пациент не найден."));

        var domainState = (Domain.Enums.ToothStateType)(short)request.NewState;

        var tooth = await unitOfWork.ToothStates.GetAsync(request.PatientId, request.ToothNumber, cancellationToken);
        if (tooth is null)
        {
            // First record for this tooth
            tooth = ToothState.Create(request.PatientId, request.ToothNumber, domainState);
            await unitOfWork.ToothStates.AddAsync(tooth, cancellationToken);
        }
        else
        {
            var oldState = tooth.ChangeState(domainState);
            var historyEntry = ToothStateHistory.Create(
                request.PatientId, request.ToothNumber,
                oldState, domainState,
                request.VisitId, request.Comment);

            await unitOfWork.ToothStateHistory.AddAsync(historyEntry, cancellationToken);
        }

        await unitOfWork.AuditLogs.AddAsync(
            AuditLog.Create("TOOTH_UPDATED", "ToothState", tooth.Id, null), cancellationToken);

        await ExfoliateDeciduousPredecessorAsync(request.PatientId, request.ToothNumber, request.VisitId, unitOfWork, cancellationToken);

        return Result.Success(mapper.Map<ToothStateDto>(tooth));
    }

    /// <summary>
    /// Смена прикуса (см. промпт 31 аудита): если для зуба, который сейчас обновили, есть молочный
    /// предшественник в той же позиции (11↔51 и т.д.) и у него ещё есть запись в ToothStates, не
    /// помеченная Exfoliated/Extracted/Missing — считаем, что он выпал, и переводим его в Exfoliated
    /// с записью в историю. Одонтограмма не должна показывать активными молочный и постоянный зуб
    /// одной позиции одновременно.
    /// </summary>
    private static async Task ExfoliateDeciduousPredecessorAsync(
        Guid patientId, short toothNumber, Guid? visitId, IUnitOfWork unitOfWork, CancellationToken cancellationToken)
    {
        if (!DentalConstants.DeciduousPredecessorByPermanentTooth.TryGetValue(toothNumber, out var predecessorNumber))
            return;

        var predecessor = await unitOfWork.ToothStates.GetAsync(patientId, predecessorNumber, cancellationToken);
        if (predecessor is null)
            return;

        if (predecessor.State is Domain.Enums.ToothStateType.Exfoliated
            or Domain.Enums.ToothStateType.Extracted
            or Domain.Enums.ToothStateType.Missing)
        {
            return;
        }

        var oldState = predecessor.ChangeState(Domain.Enums.ToothStateType.Exfoliated);
        await unitOfWork.ToothStateHistory.AddAsync(
            ToothStateHistory.Create(
                patientId, predecessorNumber, oldState, Domain.Enums.ToothStateType.Exfoliated,
                visitId, "Автоматически: сменился постоянным зубом."),
            cancellationToken);
    }
}

// ---------------------------------------------------------------------------

public sealed record AddToothSurfaceRecordCommand(
    Guid PatientId,
    short ToothNumber,
    IReadOnlyList<string> SurfaceCodes,
    Shared.Enums.ToothStateType Status,
    string? Diagnosis,
    string? Icd10Code,
    string? Icd11Code,
    Guid? VisitId,
    string? DoctorComment) : ICommand<IReadOnlyList<ToothSurfaceHistoryDto>>;

public sealed class AddToothSurfaceRecordCommandValidator : AbstractValidator<AddToothSurfaceRecordCommand>
{
    // "I" (режущий край) добавлен для 3D-одонтограммы (§6/§7 ТЗ на 3D) — 2D-режим
    // по-прежнему всегда передаёт "O" и для окклюзионной, и для режущей поверхности.
    private static readonly string[] ValidSurfaceCodes = ["M", "D", "O", "I", "B", "L"];

    public AddToothSurfaceRecordCommandValidator()
    {
        RuleFor(x => x.PatientId).NotEmpty();
        RuleFor(x => x.ToothNumber).Must(n => DentalConstants.AllToothNumbers.Contains(n))
            .WithMessage("Некорректный номер зуба по FDI.");
        RuleFor(x => x.SurfaceCodes).NotEmpty()
            .WithMessage("Нужно выбрать хотя бы одну поверхность.");
        RuleForEach(x => x.SurfaceCodes).Must(c => ValidSurfaceCodes.Contains(c))
            .WithMessage("Некорректный код поверхности (допустимо: M, D, O, I, B, L).");
        RuleFor(x => x.SurfaceCodes).Must(codes => codes.Distinct().Count() == codes.Count)
            .WithMessage("Поверхности не должны повторяться.");
        RuleFor(x => x.Diagnosis).MaximumLength(255);
    }
}

/// <summary>
/// Сохраняет диагноз/статус сразу для набора поверхностей одного зуба одним вызовом (мультивыбор,
/// ADR 010 доработка №1). Команда — единая транзакция (см. <see cref="ICommand{TResponse}"/> →
/// <see cref="Application.Common.ITransactionalRequest"/> → <see cref="Behaviors.TransactionBehavior{TRequest,TResponse}"/>):
/// либо все записи по всем выбранным поверхностям сохраняются, либо ни одной.
/// </summary>
public sealed class AddToothSurfaceRecordCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<AddToothSurfaceRecordCommand, Result<IReadOnlyList<ToothSurfaceHistoryDto>>>
{
    public async Task<Result<IReadOnlyList<ToothSurfaceHistoryDto>>> Handle(
        AddToothSurfaceRecordCommand request, CancellationToken cancellationToken)
    {
        var patient = await unitOfWork.Patients.GetByIdAsync(request.PatientId, cancellationToken);
        if (patient is null)
            return Result.Failure<IReadOnlyList<ToothSurfaceHistoryDto>>(Error.NotFound("Patient.NotFound", "Пациент не найден."));

        var domainStatus = (Domain.Enums.ToothStateType)(short)request.Status;

        var tooth = await unitOfWork.ToothStates.GetAsync(request.PatientId, request.ToothNumber, cancellationToken);

        // Клиническая осмысленность (см. промпт 29 аудита): на удалённый/отсутствующий зуб нельзя
        // завести новую лечебную запись — только явный перевод в Implant (зуб восстановлен имплантом).
        if (tooth is not null
            && tooth.State is Domain.Enums.ToothStateType.Extracted or Domain.Enums.ToothStateType.Missing
            && domainStatus != Domain.Enums.ToothStateType.Implant)
        {
            return Result.Failure<IReadOnlyList<ToothSurfaceHistoryDto>>(Error.Validation(
                "ToothSurface.ToothNotTreatable",
                "Зуб отмечен как удалённый/отсутствующий — лечение возможно только через перевод в статус «Имплант»."));
        }

        if (tooth is null)
        {
            tooth = ToothState.Create(request.PatientId, request.ToothNumber, domainStatus);
            await unitOfWork.ToothStates.AddAsync(tooth, cancellationToken);
        }
        else if (tooth.State != domainStatus)
        {
            var oldState = tooth.ChangeState(domainStatus);
            await unitOfWork.ToothStateHistory.AddAsync(
                ToothStateHistory.Create(request.PatientId, request.ToothNumber, oldState, domainStatus, request.VisitId, request.DoctorComment),
                cancellationToken);
        }

        var results = new List<ToothSurfaceHistoryDto>(request.SurfaceCodes.Count);
        foreach (var surfaceCode in request.SurfaceCodes)
        {
            var surfaceRecord = ToothSurfaceHistory.Create(
                tooth.Id, surfaceCode, domainStatus,
                request.Diagnosis, request.Icd10Code, request.Icd11Code,
                request.VisitId, request.DoctorComment);

            await unitOfWork.ToothSurfaceHistory.AddAsync(surfaceRecord, cancellationToken);

            await unitOfWork.AuditLogs.AddAsync(
                AuditLog.Create("TOOTH_SURFACE_UPDATED", "ToothSurfaceHistory", surfaceRecord.Id, null), cancellationToken);

            results.Add(new ToothSurfaceHistoryDto(
                surfaceRecord.Id, request.ToothNumber, surfaceRecord.SurfaceCode,
                (Shared.Enums.ToothStateType)(short)surfaceRecord.Status, surfaceRecord.Diagnosis,
                surfaceRecord.Icd10Code, surfaceRecord.Icd11Code, surfaceRecord.VisitId,
                surfaceRecord.ChangedAt, surfaceRecord.DoctorComment));
        }

        return Result.Success<IReadOnlyList<ToothSurfaceHistoryDto>>(results);
    }
}

// ---------------------------------------------------------------------------

/// <summary>
/// Сквозная связка «выбрал зуб → поставил диагноз → выполнил процедуру» одной транзакцией
/// (ADR 010, доработка №2 — прежде <see cref="AddToothSurfaceRecordCommand"/> не была связана ни с
/// процедурой, ни со счётом визита, ни со складом). Команда — <see cref="ICommand{TResponse}"/>,
/// значит уже обёрнута <see cref="Behaviors.TransactionBehavior{TRequest,TResponse}"/>: если склад
/// откажет списывать материал, откатывается вся операция целиком — и уже добавленная в рамках этого
/// вызова история по зубу, и позиция в счёте визита.
/// </summary>
public sealed record SaveToothTreatmentCommand(
    Guid PatientId,
    Guid VisitId,
    short ToothNumber,
    IReadOnlyList<string> SurfaceCodes,
    Shared.Enums.ToothStateType Status,
    string? Diagnosis,
    string? Icd10Code,
    string? Icd11Code,
    string? DoctorComment,
    Guid ProcedureId,
    int Quantity,
    decimal? PriceOverride,
    Guid? TreatmentPlanItemId) : ICommand<SaveToothTreatmentResultDto>;

public sealed class SaveToothTreatmentCommandValidator : AbstractValidator<SaveToothTreatmentCommand>
{
    private static readonly string[] ValidSurfaceCodes = ["M", "D", "O", "I", "B", "L"];

    public SaveToothTreatmentCommandValidator()
    {
        RuleFor(x => x.PatientId).NotEmpty();
        RuleFor(x => x.VisitId).NotEmpty();
        RuleFor(x => x.ProcedureId).NotEmpty();
        RuleFor(x => x.ToothNumber).Must(n => DentalConstants.AllToothNumbers.Contains(n))
            .WithMessage("Некорректный номер зуба по FDI.");
        RuleFor(x => x.SurfaceCodes).NotEmpty()
            .WithMessage("Нужно выбрать хотя бы одну поверхность.");
        RuleForEach(x => x.SurfaceCodes).Must(c => ValidSurfaceCodes.Contains(c))
            .WithMessage("Некорректный код поверхности (допустимо: M, D, O, I, B, L).");
        RuleFor(x => x.SurfaceCodes).Must(codes => codes.Distinct().Count() == codes.Count)
            .WithMessage("Поверхности не должны повторяться.");
        RuleFor(x => x.Quantity).GreaterThan(0);
        RuleFor(x => x.PriceOverride).GreaterThanOrEqualTo(0m).When(x => x.PriceOverride.HasValue);
        RuleFor(x => x.Diagnosis).MaximumLength(255);
    }
}

public sealed class SaveToothTreatmentCommandHandler(
    IUnitOfWork unitOfWork, IMaterialConsumptionService materialConsumption)
    : IRequestHandler<SaveToothTreatmentCommand, Result<SaveToothTreatmentResultDto>>
{
    public async Task<Result<SaveToothTreatmentResultDto>> Handle(
        SaveToothTreatmentCommand request, CancellationToken cancellationToken)
    {
        var patient = await unitOfWork.Patients.GetByIdAsync(request.PatientId, cancellationToken);
        if (patient is null)
            return Result.Failure<SaveToothTreatmentResultDto>(Error.NotFound("Patient.NotFound", "Пациент не найден."));

        var procedure = await unitOfWork.Procedures.GetByIdAsync(request.ProcedureId, cancellationToken);
        if (procedure is null)
            return Result.Failure<SaveToothTreatmentResultDto>(Error.NotFound("Procedure.NotFound", "Процедура не найдена."));

        var visit = await unitOfWork.Visits.GetByIdWithItemsAsync(request.VisitId, cancellationToken);
        if (visit is null || visit.PatientId != request.PatientId)
            return Result.Failure<SaveToothTreatmentResultDto>(Error.NotFound("Visit.NotFound", "Визит не найден."));

        var domainStatus = (Domain.Enums.ToothStateType)(short)request.Status;

        var tooth = await unitOfWork.ToothStates.GetAsync(request.PatientId, request.ToothNumber, cancellationToken);

        // Клиническая осмысленность (см. промпт 29 аудита, унаследовано из AddToothSurfaceRecordCommand):
        // на удалённый/отсутствующий зуб нельзя завести новую лечебную запись — только явный перевод
        // в Implant (зуб восстановлен имплантом).
        if (tooth is not null
            && tooth.State is Domain.Enums.ToothStateType.Extracted or Domain.Enums.ToothStateType.Missing
            && domainStatus != Domain.Enums.ToothStateType.Implant)
        {
            return Result.Failure<SaveToothTreatmentResultDto>(Error.Validation(
                "ToothSurface.ToothNotTreatable",
                "Зуб отмечен как удалённый/отсутствующий — лечение возможно только через перевод в статус «Имплант»."));
        }

        if (tooth is null)
        {
            tooth = ToothState.Create(request.PatientId, request.ToothNumber, domainStatus);
            await unitOfWork.ToothStates.AddAsync(tooth, cancellationToken);
        }
        else if (tooth.State != domainStatus)
        {
            var oldState = tooth.ChangeState(domainStatus);
            await unitOfWork.ToothStateHistory.AddAsync(
                ToothStateHistory.Create(request.PatientId, request.ToothNumber, oldState, domainStatus, request.VisitId, request.DoctorComment),
                cancellationToken);
        }

        var surfaceResults = new List<ToothSurfaceHistoryDto>(request.SurfaceCodes.Count);
        foreach (var surfaceCode in request.SurfaceCodes)
        {
            var surfaceRecord = ToothSurfaceHistory.Create(
                tooth.Id, surfaceCode, domainStatus,
                request.Diagnosis, request.Icd10Code, request.Icd11Code,
                request.VisitId, request.DoctorComment,
                request.ProcedureId, request.TreatmentPlanItemId);

            await unitOfWork.ToothSurfaceHistory.AddAsync(surfaceRecord, cancellationToken);

            await unitOfWork.AuditLogs.AddAsync(
                AuditLog.Create("TOOTH_SURFACE_UPDATED", "ToothSurfaceHistory", surfaceRecord.Id, null), cancellationToken);

            surfaceResults.Add(new ToothSurfaceHistoryDto(
                surfaceRecord.Id, request.ToothNumber, surfaceRecord.SurfaceCode,
                (Shared.Enums.ToothStateType)(short)surfaceRecord.Status, surfaceRecord.Diagnosis,
                surfaceRecord.Icd10Code, surfaceRecord.Icd11Code, surfaceRecord.VisitId,
                surfaceRecord.ChangedAt, surfaceRecord.DoctorComment));
        }

        var price = request.PriceOverride ?? procedure.Price;
        var treatmentItem = visit.AddItem(request.ProcedureId, request.ToothNumber, price, request.Quantity, request.DoctorComment);

        // Списание материалов по норме — вызывается ВНУТРИ уже открытой транзакции (см. контракт
        // IMaterialConsumptionService у агента C): ошибка здесь откатывает и историю, и позицию счёта.
        var materialResult = await materialConsumption.ConsumeForProcedureAsync(
            request.VisitId, request.ProcedureId, request.Quantity, cancellationToken);

        if (materialResult.IsFailure)
            return Result.Failure<SaveToothTreatmentResultDto>(materialResult.Error);

        await unitOfWork.AuditLogs.AddAsync(
            AuditLog.Create("TOOTH_TREATMENT_SAVED", "Visit", visit.Id,
                $"ToothNumber: {request.ToothNumber}, ProcedureId: {request.ProcedureId}"),
            cancellationToken);

        return Result.Success(new SaveToothTreatmentResultDto(surfaceResults, treatmentItem.Id, visit.TotalCost));
    }
}

// ---------------------------------------------------------------------------

/// <summary>
/// Soft delete записи лечения (CT-9 брифа агента B): запись — <see cref="IImmutableRecord"/> и
/// физически не удаляется, но врач может отметить ошибочную запись отменённой. Она пропадает из
/// "текущего" среза одонтограммы (см. <see cref="GetPatientOdontogramQueryHandler"/>), но остаётся
/// видна и восстановима в таймлайне зуба (<see cref="ToothTimelineEntryDto.IsDeleted"/>).
/// </summary>
public sealed record DeleteToothSurfaceRecordCommand(Guid RecordId) : ICommand;

public sealed class DeleteToothSurfaceRecordCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<DeleteToothSurfaceRecordCommand, Result>
{
    public async Task<Result> Handle(DeleteToothSurfaceRecordCommand request, CancellationToken cancellationToken)
    {
        var record = await unitOfWork.ToothSurfaceHistory.GetByIdAsync(request.RecordId, cancellationToken);
        if (record is null)
            return Result.Failure(Error.NotFound("ToothSurfaceHistory.NotFound", "Запись лечения не найдена."));

        try
        {
            record.MarkDeleted();
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure(Error.Validation("ToothSurfaceHistory.AlreadyDeleted", ex.Message));
        }

        await unitOfWork.AuditLogs.AddAsync(
            AuditLog.Create("TOOTH_SURFACE_RECORD_DELETED", "ToothSurfaceHistory", record.Id, null), cancellationToken);

        return Result.Success();
    }
}

// ---------------------------------------------------------------------------

public sealed record RestoreToothSurfaceRecordCommand(Guid RecordId) : ICommand;

public sealed class RestoreToothSurfaceRecordCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<RestoreToothSurfaceRecordCommand, Result>
{
    public async Task<Result> Handle(RestoreToothSurfaceRecordCommand request, CancellationToken cancellationToken)
    {
        var record = await unitOfWork.ToothSurfaceHistory.GetByIdAsync(request.RecordId, cancellationToken);
        if (record is null)
            return Result.Failure(Error.NotFound("ToothSurfaceHistory.NotFound", "Запись лечения не найдена."));

        try
        {
            record.Restore();
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure(Error.Validation("ToothSurfaceHistory.NotDeleted", ex.Message));
        }

        await unitOfWork.AuditLogs.AddAsync(
            AuditLog.Create("TOOTH_SURFACE_RECORD_RESTORED", "ToothSurfaceHistory", record.Id, null), cancellationToken);

        return Result.Success();
    }
}
