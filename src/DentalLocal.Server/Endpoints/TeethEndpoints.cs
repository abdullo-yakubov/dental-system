using DentalLocal.Application.Features.Teeth;
using DentalLocal.Domain.Enums;
using DentalLocal.Server.Common;
using DentalLocal.Shared.Common;
using DentalLocal.Shared.Contracts.Teeth;
using MediatR;

namespace DentalLocal.Server.Endpoints;

public static class TeethEndpoints
{
    public static void MapTeethEndpoints(this IEndpointRouteBuilder app)
    {
        // GET /api/v1/patients/{id}/odontogram
        app.MapGet($"{ApiRoutes.Patients.Base}/{{patientId:guid}}/odontogram",
            async (Guid patientId, ISender sender, CancellationToken ct) =>
            {
                var result = await sender.Send(new GetPatientOdontogramQuery(patientId), ct);
                return result.ToApiResult();
            }).WithTags("Teeth");

        // GET /api/v1/patients/{id}/teeth/{number}/history
        app.MapGet($"{ApiRoutes.Patients.Base}/{{patientId:guid}}/teeth/{{toothNumber:int}}/history",
            async (Guid patientId, short toothNumber, ISender sender, CancellationToken ct) =>
            {
                var result = await sender.Send(new GetToothHistoryQuery(patientId, toothNumber), ct);
                return result.ToApiResult();
            }).WithTags("Teeth");

        // PUT /api/v1/patients/{id}/teeth/{number}
        app.MapPut($"{ApiRoutes.Patients.Base}/{{patientId:guid}}/teeth/{{toothNumber:int}}",
            async (Guid patientId, short toothNumber, UpdateToothRequest request, ISender sender, CancellationToken ct) =>
            {
                var command = new UpdateToothStatusCommand(
                    patientId,
                    request.ToothNumber != 0 ? request.ToothNumber : toothNumber,
                    (DentalLocal.Shared.Enums.ToothStateType)(short)request.NewState,
                    request.VisitId,
                    request.Comment);

                var result = await sender.Send(command, ct);
                return result.ToApiResult();
            }).WithTags("Teeth");

        // POST /api/v1/patients/{id}/teeth/{number}/surfaces
        app.MapPost($"{ApiRoutes.Patients.Base}/{{patientId:guid}}/teeth/{{toothNumber:int}}/surfaces",
            async (Guid patientId, short toothNumber, AddToothSurfaceRecordRequest request, ISender sender, CancellationToken ct) =>
            {
                var command = new AddToothSurfaceRecordCommand(
                    patientId, toothNumber, request.SurfaceCodes, request.Status,
                    request.Diagnosis, request.Icd10Code, request.Icd11Code,
                    request.VisitId, request.DoctorComment);

                var result = await sender.Send(command, ct);
                return result.ToApiResult();
            }).WithTags("Teeth");

        // GET /api/v1/patients/{id}/teeth/{number}/surface-history
        app.MapGet($"{ApiRoutes.Patients.Base}/{{patientId:guid}}/teeth/{{toothNumber:int}}/surface-history",
            async (Guid patientId, short toothNumber, ISender sender, CancellationToken ct) =>
            {
                var result = await sender.Send(new GetSurfaceHistoryQuery(patientId, toothNumber), ct);
                return result.ToApiResult();
            }).WithTags("Teeth");

        // POST /api/v1/patients/{id}/teeth/{number}/treatment — сквозная связка диагноз+процедура+счёт+склад
        // одной транзакцией (ADR 010, доработка №2).
        app.MapPost($"{ApiRoutes.Patients.Base}/{{patientId:guid}}/teeth/{{toothNumber:int}}/treatment",
            async (Guid patientId, short toothNumber, SaveToothTreatmentRequest request, ISender sender, CancellationToken ct) =>
            {
                var command = new SaveToothTreatmentCommand(
                    patientId, request.VisitId, toothNumber, request.SurfaceCodes, request.Status,
                    request.Diagnosis, request.Icd10Code, request.Icd11Code, request.DoctorComment,
                    request.ProcedureId, request.Quantity, request.PriceOverride, request.TreatmentPlanItemId);

                var result = await sender.Send(command, ct);
                return result.ToApiResult();
            }).WithTags("Teeth");

        // DELETE /api/v1/teeth/surface-records/{recordId} — soft delete записи лечения (CT-9).
        app.MapDelete($"{ApiRoutes.Teeth.SurfaceRecords}/{{recordId:guid}}",
            async (Guid recordId, ISender sender, CancellationToken ct) =>
            {
                var result = await sender.Send(new DeleteToothSurfaceRecordCommand(recordId), ct);
                return result.ToApiResult();
            }).WithTags("Teeth");

        // POST /api/v1/teeth/surface-records/{recordId}/restore — восстановление отменённой записи (CT-9).
        app.MapPost($"{ApiRoutes.Teeth.SurfaceRecords}/{{recordId:guid}}/restore",
            async (Guid recordId, ISender sender, CancellationToken ct) =>
            {
                var result = await sender.Send(new RestoreToothSurfaceRecordCommand(recordId), ct);
                return result.ToApiResult();
            }).WithTags("Teeth");
    }
}
