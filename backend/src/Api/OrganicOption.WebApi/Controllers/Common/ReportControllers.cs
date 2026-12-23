using Microsoft.AspNetCore.Mvc;
using OrganicOption.Application.ApplicationLogic.ReportLogic;
using OrganicOption.Shared.Base;
using OrganicOption.Shared.Mediator;
using OrganicOption.Shared.Security;

namespace OrganicOption.WebApi.Controllers.Common;

/// <summary>The same table on the screen, on paper, as CSV and as PDF (BR-84). Each app has its own query, which decides whose data it is.</summary>
public abstract class ReportControllerBase<TQuery> : BaseController where TQuery : ReportRequest, IRequest<ReportModel>
{
    [HttpPost]
    public async Task<ActionResult<ReportModel>> Get(TQuery query, CancellationToken ct) => Ok(await Mediator.Send(query, ct));

    [HttpPost, Produces("text/csv"), ProducesResponseType(typeof(FileContentResult), StatusCodes.Status200OK)]
    public Task<FileContentResult> Csv(TQuery query, CancellationToken ct)
    {
        query.MaxRows = ReportRequest.MaxRowsInCsv;
        return FileAsync(query, ReportFormat.Csv, ct);
    }

    [HttpPost, Produces("application/pdf"), ProducesResponseType(typeof(FileContentResult), StatusCodes.Status200OK)]
    public Task<FileContentResult> Pdf(TQuery query, CancellationToken ct) => FileAsync(query, ReportFormat.Pdf, ct);

    private async Task<FileContentResult> FileAsync(TQuery query, ReportFormat format, CancellationToken ct)
    {
        var file = await Mediator.Send(new ExportReportCommand { Report = await Mediator.Send(query, ct), Format = format }, ct);
        return File(file.Content, file.ContentType, file.FileName);
    }
}

[AuthorizeCustomer]
public class CustomerReportController : ReportControllerBase<GetCustomerReportQuery>;

[AuthorizeFarmer]
public class FarmerReportController : ReportControllerBase<GetFarmerReportQuery>;

[AuthorizeRider]
public class RiderReportController : ReportControllerBase<GetRiderReportQuery>;

[AuthorizeAdmin]
public class AdminReportController : ReportControllerBase<GetAdminReportQuery>;
