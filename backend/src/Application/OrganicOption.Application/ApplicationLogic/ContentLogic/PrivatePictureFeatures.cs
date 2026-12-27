using OrganicOption.Application.Common;
using OrganicOption.Common.Contracts;
using OrganicOption.Shared.Exceptions;
using OrganicOption.Shared.Mediator;

namespace OrganicOption.Application.ApplicationLogic.ContentLogic;

public sealed record PictureContent(byte[] Content, string ContentType);

/// <summary>BR-126: a private picture by its short-lived link (<see cref="IPrivateFileLinks"/>).</summary>
public class GetPrivatePictureQuery : IRequest<PictureContent>
{
    public string Token { get; set; } = string.Empty;

    public class Handler : IRequestHandler<GetPrivatePictureQuery, PictureContent>
    {
        private readonly IPrivateFileLinks _links;
        private readonly IFileStorage _files;

        public Handler(IPrivateFileLinks links, IFileStorage files)
        {
            _links = links;
            _files = files;
        }

        public async Task<PictureContent> Handle(GetPrivatePictureQuery request, CancellationToken cancellationToken)
        {
            var url = _links.Open(request.Token) ?? throw new NotFoundException(ErrorMessages.PictureLinkOld);
            if (!await _files.ExistsAsync(url, cancellationToken)) throw new NotFoundException(ErrorMessages.PictureLinkOld);
            return new PictureContent(await _files.ReadAsync(url, cancellationToken), DeliveryLogic.ProofPhotos.ContentTypeOf(url));
        }
    }
}
