using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using OrganicOption.Common.Contracts;
using OrganicOption.Shared.Mediator;

namespace OrganicOption.Application.ApplicationLogic.JobLogic;

/// <summary>Addresses of all public pictures (products, shops, blog), newest products first.</summary>
public class GetPublicPictureUrlsQuery : IRequest<IReadOnlyList<string>>
{
    public class Handler : IRequestHandler<GetPublicPictureUrlsQuery, IReadOnlyList<string>>
    {
        private readonly ICoreService _service;
        public Handler(ICoreService service) => _service = service;

        public async Task<IReadOnlyList<string>> Handle(GetPublicPictureUrlsQuery request, CancellationToken cancellationToken)
        {
            var context = _service.Context;
            var products = await context.ProductImages.OrderByDescending(i => i.Product!.CreatedDateTime).ThenBy(i => i.SortOrder).Select(i => i.Url).ToListAsync(cancellationToken);
            var shops = await context.Shops.Select(s => new { s.LogoUrl, s.CoverImageUrl }).ToListAsync(cancellationToken);
            var covers = await context.BlogPosts.Select(b => b.CoverImageUrl).ToListAsync(cancellationToken);
            return products.Concat(shops.SelectMany(s => new[] { s.LogoUrl, s.CoverImageUrl })).Concat(covers)
                .OfType<string>().Where(url => url.Length > 0).Distinct().ToList();
        }
    }
}

/// <summary>Worker job (BE-102): makes the small forms of pictures that were stored without them. Returns how many were made.</summary>
public class AddPictureVariantsCommand : IRequest<int>
{
    public IReadOnlyList<string> Urls { get; set; } = Array.Empty<string>();

    public class Handler : IRequestHandler<AddPictureVariantsCommand, int>
    {
        private readonly IPictureStorage _pictures;
        private readonly ILogger<Handler> _logger;

        public Handler(IPictureStorage pictures, ILogger<Handler> logger)
        {
            _pictures = pictures;
            _logger = logger;
        }

        public async Task<int> Handle(AddPictureVariantsCommand request, CancellationToken cancellationToken)
        {
            var made = 0;
            foreach (var url in request.Urls)
                try
                {
                    if (await _pictures.AddVariantsAsync(url, cancellationToken)) made++;
                }
                catch (ValidationException)
                {
                    // A broken old file stays as it is: the apps show the original address.
                    _logger.LogWarning("No small forms for {Url}: the picture cannot be read", url);
                }
            return made;
        }
    }
}
