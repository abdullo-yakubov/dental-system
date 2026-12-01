using DentalLocal.Application.Common;
using DentalLocal.Application.Features.Analytics;
using DentalLocal.Application.Features.Payments;
using DentalLocal.Domain.Entities;
using DentalLocal.Domain.Repositories;
using DentalLocal.Server.Common;
using MediatR;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;

namespace DentalLocal.Server.Endpoints;

public static class ReportEndpoints
{
    private const string ExcelMimeType = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";

    public static void MapReportEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/reports").WithTags("Reports");

        // GET /api/v1/reports/patients/{id}/agreement
        group.MapGet("/patients/{id:guid}/agreement", async (Guid id, IUnitOfWork unitOfWork, IPdfService pdfService, CancellationToken ct) =>
        {
            var result = await GetPatientAsync(id, unitOfWork, ct);
            return result.ToFileResult(patient =>
                Results.File(pdfService.GenerateAgreementPdf(patient), "application/pdf", $"Договор_{patient.LastName}.pdf"));
        });

        // GET /api/v1/reports/patients/{id}/consent
        group.MapGet("/patients/{id:guid}/consent", async (Guid id, IUnitOfWork unitOfWork, IPdfService pdfService, CancellationToken ct) =>
        {
            var result = await GetPatientAsync(id, unitOfWork, ct);
            return result.ToFileResult(patient =>
                Results.File(pdfService.GenerateConsentPdf(patient), "application/pdf", $"Согласие_{patient.LastName}.pdf"));
        });

        // GET /api/v1/reports/visits/{id}/prescription
        group.MapGet("/visits/{id:guid}/prescription", async (Guid id, IUnitOfWork unitOfWork, IPdfService pdfService, CancellationToken ct) =>
        {
            var result = await GetVisitAsync(id, unitOfWork, ct);
            return result.ToFileResult(visit =>
                Results.File(pdfService.GeneratePrescriptionPdf(visit), "application/pdf", $"Рецепт_{visit.Patient?.LastName ?? ""}.pdf"));
        });

        // GET /api/v1/reports/visits/{id}/invoice
        group.MapGet("/visits/{id:guid}/invoice", async (Guid id, IUnitOfWork unitOfWork, IPdfService pdfService, CancellationToken ct) =>
        {
            var result = await GetVisitAsync(id, unitOfWork, ct);
            return result.ToFileResult(visit =>
                Results.File(pdfService.GenerateInvoicePdf(visit), "application/pdf", $"Чек_{visit.Patient?.LastName ?? ""}.pdf"));
        });

        // POST /api/v1/reports/debtors/export -> 202 Accepted { jobId }. Список должников может быть
        // большим (сотни тысяч строк в теории) — генерация Excel идёт через job-раннер вне HTTP-запроса
        // (см. промпт 47 аудита), готовый файл скачивается отдельным GET после Succeeded.
        group.MapPost("/debtors/export", (IJobQueue jobQueue) =>
        {
            var jobId = jobQueue.Enqueue("report.debtors-export", async (id, services, _, ct) =>
            {
                var jobSender = services.GetRequiredService<ISender>();
                var excelService = services.GetRequiredService<IExcelExportService>();
                var resultStore = services.GetRequiredService<IJobResultStore>();

                var result = await jobSender.Send(new SearchDebtsQuery(null, null, 1, 100_000), ct);
                if (result.IsFailure)
                    throw new InvalidOperationException(result.Error.Message);

                var bytes = excelService.ExportDebtors(result.Value.Items);
                resultStore.Set(id, bytes, ExcelMimeType, "Должники.xlsx", TimeSpan.FromHours(1));
            });

            return Results.Accepted(value: jobId);
        }).WithRequestTimeout(RequestTimeoutPolicies.Long);

        // GET /api/v1/reports/download/{jobId} — забрать результат завершённой джобы экспорта.
        group.MapGet("/download/{jobId:guid}", (Guid jobId, IJobResultStore resultStore) =>
        {
            var result = resultStore.TryGet(jobId, out var content, out var contentType, out var fileName)
                ? Result.Success((Content: content, ContentType: contentType, FileName: fileName))
                : Result.Failure<(byte[] Content, string ContentType, string FileName)>(
                    Error.NotFound("Report.ResultNotReady", "Результат ещё не готов или устарел."));

            return result.ToFileResult(r => Results.File(r.Content, r.ContentType, r.FileName));
        });

        // GET /api/v1/reports/procedures/export
        group.MapGet("/procedures/export", async (int? count, ISender sender, IExcelExportService excel, CancellationToken ct) =>
        {
            var result = await sender.Send(new GetTopProceduresQuery(count ?? 20), ct);
            return result.ToFileResult(stats => Results.File(excel.ExportTopProcedures(stats), ExcelMimeType, "Топ_процедур.xlsx"));
        }).WithRequestTimeout(RequestTimeoutPolicies.Long);

        // GET /api/v1/reports/workload/export
        group.MapGet("/workload/export", async (DateOnly? from, DateOnly? to, ISender sender, IExcelExportService excel, CancellationToken ct) =>
        {
            var result = await sender.Send(new GetDoctorWorkloadStatsQuery(from, to), ct);
            return result.ToFileResult(stats => Results.File(excel.ExportWorkloadStats(stats), ExcelMimeType, "Загрузка_врача.xlsx"));
        }).WithRequestTimeout(RequestTimeoutPolicies.Long);
    }

    private static async Task<Result<Patient>> GetPatientAsync(Guid id, IUnitOfWork unitOfWork, CancellationToken ct)
    {
        var patient = await unitOfWork.Patients.GetByIdAsync(id, ct);
        return patient is null
            ? Result.Failure<Patient>(Error.NotFound("Patient.NotFound", "Пациент не найден."))
            : Result.Success(patient);
    }

    private static async Task<Result<Visit>> GetVisitAsync(Guid id, IUnitOfWork unitOfWork, CancellationToken ct)
    {
        var visit = await unitOfWork.Visits.GetByIdWithItemsAsync(id, ct);
        return visit is null
            ? Result.Failure<Visit>(Error.NotFound("Visit.NotFound", "Визит не найден."))
            : Result.Success(visit);
    }
}
