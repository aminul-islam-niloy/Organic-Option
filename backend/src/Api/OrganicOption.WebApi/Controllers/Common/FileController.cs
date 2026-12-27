using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using OrganicOption.Application.ApplicationLogic.ContentLogic;
using OrganicOption.Shared.Base;

namespace OrganicOption.WebApi.Controllers.Common;

/// <summary>Private pictures (customer service, complaints) by a link that works for one to two hours (BR-126).</summary>
public class FileController : BaseController
{
    /// <summary>No sign-in: the signed link is the permission, so a picture tag of the app can use it.</summary>
    [HttpGet("{token}"), AllowAnonymous]
    public async Task<IActionResult> Picture(string token, CancellationToken ct)
    {
        var picture = await Mediator.Send(new GetPrivatePictureQuery { Token = token }, ct);
        Response.Headers.CacheControl = "private, max-age=3600";
        return File(picture.Content, picture.ContentType);
    }
}
