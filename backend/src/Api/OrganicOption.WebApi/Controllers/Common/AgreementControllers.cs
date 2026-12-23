using Microsoft.AspNetCore.Mvc;
using OrganicOption.Application.ApplicationLogic.AgreementLogic;
using OrganicOption.Domain.Enums;
using OrganicOption.Shared.Base;
using OrganicOption.Shared.Security;

namespace OrganicOption.WebApi.Controllers.Common;

/// <summary>BR-86: the agreement of the farmer's shop or the rider, the own percent, and signing it.</summary>
public abstract class MyAgreementControllerBase : BaseController
{
    protected abstract AgreementParty Party { get; }

    /// <summary>204 while there is no shop / rider profile yet.</summary>
    [HttpGet]
    public async Task<ActionResult<MyAgreementModel?>> Get(CancellationToken ct) => Ok(await Mediator.Send(new GetMyAgreementQuery { Party = Party }, ct));

    [HttpPost, RequestSizeLimit(1024 * 1024)]
    public async Task<ActionResult<Guid>> Sign(SignAgreementCommand command, CancellationToken ct)
    {
        command.Party = Party;
        return Ok(await Mediator.Send(command, ct));
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<SignedAgreementModel>> Signed(Guid id, CancellationToken ct) => Ok(await Mediator.Send(new GetSignedAgreementQuery { Id = id }, ct));

    [HttpGet("{id:guid}"), Produces("application/pdf"), ProducesResponseType(typeof(FileContentResult), StatusCodes.Status200OK)]
    public async Task<FileContentResult> Pdf(Guid id, CancellationToken ct)
    {
        var file = await Mediator.Send(new ExportSignedAgreementQuery { Id = id }, ct);
        return File(file.Content, file.ContentType, file.FileName);
    }
}

[AuthorizeFarmer]
public class FarmerAgreementController : MyAgreementControllerBase
{
    protected override AgreementParty Party => AgreementParty.Farmer;
}

[AuthorizeRider]
public class RiderAgreementController : MyAgreementControllerBase
{
    protected override AgreementParty Party => AgreementParty.Rider;
}

/// <summary>BR-86: percent with history and signatures per shop / rider, and the agreement texts.</summary>
[AuthorizeAdmin]
public class AdminAgreementController : BaseController
{
    [HttpGet("{party}/{ownerId:guid}")]
    public async Task<ActionResult<AdminAgreementModel>> Get(AgreementParty party, Guid ownerId, CancellationToken ct) =>
        Ok(await Mediator.Send(new GetAgreementForAdminQuery { Party = party, OwnerId = ownerId }, ct));

    [HttpPost]
    public async Task<ActionResult<bool>> SetPercent(SetAgreementPercentCommand command, CancellationToken ct) => Ok(await Mediator.Send(command, ct));

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<SignedAgreementModel>> Signed(Guid id, CancellationToken ct) => Ok(await Mediator.Send(new GetSignedAgreementQuery { Id = id }, ct));

    [HttpGet("{id:guid}"), Produces("application/pdf"), ProducesResponseType(typeof(FileContentResult), StatusCodes.Status200OK)]
    public async Task<FileContentResult> Pdf(Guid id, CancellationToken ct)
    {
        var file = await Mediator.Send(new ExportSignedAgreementQuery { Id = id }, ct);
        return File(file.Content, file.ContentType, file.FileName);
    }

    [HttpGet]
    public async Task<ActionResult<AdminAgreementTextsModel>> Texts(CancellationToken ct) => Ok(await Mediator.Send(new GetAgreementTextsQuery(), ct));

    [HttpPost]
    public async Task<ActionResult<Guid>> SaveDraft(SaveAgreementDraftCommand command, CancellationToken ct) => Ok(await Mediator.Send(command, ct));

    [HttpPost]
    public async Task<ActionResult<bool>> Publish(PublishAgreementTextCommand command, CancellationToken ct) => Ok(await Mediator.Send(command, ct));

    [HttpPost("{id:guid}")]
    public async Task<ActionResult<bool>> DeleteDraft(Guid id, CancellationToken ct) => Ok(await Mediator.Send(new DeleteAgreementDraftCommand { Id = id }, ct));
}
