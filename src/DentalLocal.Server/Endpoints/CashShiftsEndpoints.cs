using DentalLocal.Application.Features.CashShifts;
using DentalLocal.Server.Common;
using DentalLocal.Shared.Common;
using DentalLocal.Shared.Contracts.CashShifts;
using MediatR;

namespace DentalLocal.Server.Endpoints;

public static class CashShiftsEndpoints
{
    public static void MapCashShiftsEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup(ApiRoutes.CashShifts.Base).WithTags("CashShifts");

        // GET /api/v1/cash-shifts/open — текущая открытая смена (null, если нет).
        group.MapGet("/open", async (ISender sender, CancellationToken ct) =>
        {
            var result = await sender.Send(new GetOpenCashShiftQuery(), ct);
            return result.ToApiResult();
        });

        // GET /api/v1/cash-shifts?page=1&pageSize=20
        group.MapGet("", async (int? page, int? pageSize, ISender sender, CancellationToken ct) =>
        {
            var result = await sender.Send(new SearchCashShiftsQuery(page ?? 1, pageSize ?? 20), ct);
            return result.ToApiResult();
        });

        // GET /api/v1/cash-shifts/{id}/report
        group.MapGet("/{id:guid}/report", async (Guid id, ISender sender, CancellationToken ct) =>
        {
            var result = await sender.Send(new GetCashShiftReportQuery(id), ct);
            return result.ToApiResult();
        });

        // POST /api/v1/cash-shifts
        group.MapPost("", async (OpenCashShiftRequest request, ISender sender, CancellationToken ct) =>
        {
            var result = await sender.Send(new OpenCashShiftCommand(request.OpeningCashAmount), ct);
            return result.ToCreatedResult(dto => $"{ApiRoutes.CashShifts.Base}/{dto.Id}/report");
        });

        // POST /api/v1/cash-shifts/{id}/close
        group.MapPost("/{id:guid}/close", async (Guid id, CloseCashShiftRequest request, ISender sender, CancellationToken ct) =>
        {
            var result = await sender.Send(new CloseCashShiftCommand(id, request.ClosingCashAmount, request.Notes), ct);
            return result.ToApiResult();
        });
    }
}
