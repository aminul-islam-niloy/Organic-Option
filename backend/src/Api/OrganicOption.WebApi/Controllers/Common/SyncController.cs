using OrganicOption.WebApi.Infrastructure;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.Mvc;
using OrganicOption.Application.ApplicationLogic.DeliveryLogic;
using OrganicOption.Application.ApplicationLogic.SyncLogic;
using OrganicOption.Shared.Base;

namespace OrganicOption.WebApi.Controllers.Common;

/// <summary>BR-101: changes that the farmer, rider or customer app made while the phone had no internet. Every kind checks its role.</summary>
public class SyncController : BaseController
{
    /// <summary>
    /// 1 to 50 changes, oldest first; the answers come in the same order. A number that was sent before gives the first answer again
    /// (<c>already_applied</c>). 503 = nothing is lost, send the same list again later.
    /// </summary>
    [HttpPost, RequestSizeLimit(2 * 1024 * 1024)]
    public async Task<ActionResult<IReadOnlyList<SyncOperationResultModel>>> Push(PushSyncOperationsCommand command, CancellationToken ct) => Ok(await Mediator.Send(command, ct));

    /// <summary>
    /// A photo (form field <c>file</c>) of a change that was sent before: a product can get several, one per call; goods at the door and
    /// goods taken keep the first one. The same photo sent again is answered as saved and changes nothing.
    /// </summary>
    [HttpPost("{operationId:guid}"), EnableRateLimiting(ApiSetup.PolicyUpload), RequestSizeLimit(11 * 1024 * 1024)]
    public async Task<ActionResult<bool>> Photo(Guid operationId, IFormFile file, CancellationToken ct)
    {
        await using var stream = file.OpenReadStream();
        return Ok(await Mediator.Send(new AddSyncPhotoCommand { OperationId = operationId, Photo = new PhotoUpload(stream, file.ContentType) }, ct));
    }
}

/// <summary>BR-102: private photos of a hand-over.</summary>
public class DeliveryProofController : BaseController
{
    /// <summary>Only for the customer of the order, the rider who took it, and admins.</summary>
    [HttpGet("{id:guid}"), Produces("image/jpeg", "image/png", "image/webp"), ProducesResponseType(typeof(FileContentResult), StatusCodes.Status200OK)]
    public async Task<FileContentResult> Photo(Guid id, CancellationToken ct)
    {
        var photo = await Mediator.Send(new GetProofPhotoQuery { ProofId = id }, ct);
        Response.Headers.CacheControl = "private, max-age=3600";
        return File(photo.Content, photo.ContentType);
    }
}
