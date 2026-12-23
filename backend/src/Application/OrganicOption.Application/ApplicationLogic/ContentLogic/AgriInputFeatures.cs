using FluentValidation;
using Microsoft.EntityFrameworkCore;
using OrganicOption.Application.Common;
using OrganicOption.Common.Contracts;
using OrganicOption.Domain.Entities;
using OrganicOption.Domain.Enums;
using OrganicOption.Shared.Exceptions;
using OrganicOption.Shared.Mediator;

namespace OrganicOption.Application.ApplicationLogic.ContentLogic;

// BR-79 farmer aid: prices of farm inputs and services (crop medicine, fertilizer, seed, feed, tools, machine rent,
// services), published by admins in English and Bangla.

public class AgriInputPriceModel
{
    public Guid Id { get; set; }
    public AgriInputType Type { get; set; }
    public AgriBranch? Branch { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Unit { get; set; } = string.Empty;
    public decimal MinPrice { get; set; }
    public decimal MaxPrice { get; set; }
    /// <summary>Use, dose or caution (markdown).</summary>
    public string? Note { get; set; }
    public string? Source { get; set; }
    public DateOnly EffectiveDate { get; set; }
}

public class GetAgriInputPricesQuery : IRequest<IReadOnlyList<AgriInputPriceModel>>
{
    public AgriInputType? Type { get; set; }
    public AgriBranch? Branch { get; set; }

    public class Handler : IRequestHandler<GetAgriInputPricesQuery, IReadOnlyList<AgriInputPriceModel>>
    {
        private readonly ICoreService _service;
        public Handler(ICoreService service) => _service = service;

        public async Task<IReadOnlyList<AgriInputPriceModel>> Handle(GetAgriInputPricesQuery request, CancellationToken cancellationToken)
        {
            var bangla = _service.CurrentLocale == Locales.Bangla;
            var query = _service.Context.AgriInputPrices.AsNoTracking().Where(p => p.IsPublished);
            if (request.Type is { } type) query = query.Where(p => p.Type == type);
            if (request.Branch is { } branch) query = query.Where(p => p.Branch == branch || p.Branch == null);
            var rows = await query.OrderBy(p => p.Type).ThenBy(p => p.NameEn).ThenBy(p => p.Id).Take(500).ToListAsync(cancellationToken);
            return rows.Select(p => new AgriInputPriceModel
            {
                Id = p.Id, Type = p.Type, Branch = p.Branch, MinPrice = p.MinPrice, MaxPrice = p.MaxPrice, Source = p.Source,
                EffectiveDate = p.EffectiveDate,
                Name = ContentPageRules.Pick(bangla, p.NameEn, p.NameBn),
                Unit = ContentPageRules.Pick(bangla, p.UnitEn, p.UnitBn),
                Note = bangla && !string.IsNullOrWhiteSpace(p.NoteBn) ? p.NoteBn : p.NoteEn
            }).ToList();
        }
    }
}

public class AdminAgriInputPriceModel
{
    public Guid Id { get; set; }
    public AgriInputType Type { get; set; }
    public AgriBranch? Branch { get; set; }
    public string NameEn { get; set; } = string.Empty;
    public string NameBn { get; set; } = string.Empty;
    public string UnitEn { get; set; } = string.Empty;
    public string UnitBn { get; set; } = string.Empty;
    public decimal MinPrice { get; set; }
    public decimal MaxPrice { get; set; }
    public string? NoteEn { get; set; }
    public string? NoteBn { get; set; }
    public string? Source { get; set; }
    public DateOnly EffectiveDate { get; set; }
    public bool IsPublished { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}

public class GetAgriInputPricesForAdminQuery : IRequest<IReadOnlyList<AdminAgriInputPriceModel>>
{
    public class Handler : IRequestHandler<GetAgriInputPricesForAdminQuery, IReadOnlyList<AdminAgriInputPriceModel>>
    {
        private readonly ICoreService _service;
        public Handler(ICoreService service) => _service = service;

        public async Task<IReadOnlyList<AdminAgriInputPriceModel>> Handle(GetAgriInputPricesForAdminQuery request, CancellationToken cancellationToken) =>
            await _service.Context.AgriInputPrices.AsNoTracking()
                .OrderBy(p => p.Type).ThenBy(p => p.NameEn).ThenBy(p => p.Id)
                .Select(p => new AdminAgriInputPriceModel
                {
                    Id = p.Id, Type = p.Type, Branch = p.Branch, NameEn = p.NameEn, NameBn = p.NameBn, UnitEn = p.UnitEn, UnitBn = p.UnitBn,
                    MinPrice = p.MinPrice, MaxPrice = p.MaxPrice, NoteEn = p.NoteEn, NoteBn = p.NoteBn, Source = p.Source,
                    EffectiveDate = p.EffectiveDate, IsPublished = p.IsPublished, UpdatedAt = p.LastModifiedDateTime ?? p.CreatedDateTime
                })
                .ToListAsync(cancellationToken);
    }
}

public class UpsertAgriInputPriceCommand : IRequest<Guid>
{
    public Guid? Id { get; set; }
    public AgriInputType Type { get; set; } = AgriInputType.CropMedicine;
    public AgriBranch? Branch { get; set; }
    public string NameEn { get; set; } = string.Empty;
    public string NameBn { get; set; } = string.Empty;
    public string UnitEn { get; set; } = string.Empty;
    public string UnitBn { get; set; } = string.Empty;
    public decimal MinPrice { get; set; }
    public decimal MaxPrice { get; set; }
    public string? NoteEn { get; set; }
    public string? NoteBn { get; set; }
    public string? Source { get; set; }
    public DateOnly EffectiveDate { get; set; }
    public bool IsPublished { get; set; } = true;

    public class Handler : IRequestHandler<UpsertAgriInputPriceCommand, Guid>
    {
        private readonly ICoreService _service;
        public Handler(ICoreService service) => _service = service;

        public async Task<Guid> Handle(UpsertAgriInputPriceCommand request, CancellationToken cancellationToken)
        {
            AgriInputPrice price;
            if (request.Id is { } id)
                price = await _service.Context.AgriInputPrices.FirstOrDefaultAsync(p => p.Id == id, cancellationToken)
                        ?? throw new NotFoundException(ErrorMessages.InputPriceNotFound);
            else
            {
                price = new AgriInputPrice { Id = Guid.NewGuid() };
                _service.Context.AgriInputPrices.Add(price);
            }

            price.Type = request.Type;
            price.Branch = request.Branch;
            price.NameEn = request.NameEn.Trim();
            price.NameBn = request.NameBn.Trim();
            price.UnitEn = request.UnitEn.Trim();
            price.UnitBn = request.UnitBn.Trim();
            price.MinPrice = Money.Round(request.MinPrice);
            price.MaxPrice = Money.Round(request.MaxPrice);
            price.NoteEn = string.IsNullOrWhiteSpace(request.NoteEn) ? null : request.NoteEn.Trim();
            price.NoteBn = string.IsNullOrWhiteSpace(request.NoteBn) ? null : request.NoteBn.Trim();
            price.Source = string.IsNullOrWhiteSpace(request.Source) ? null : request.Source.Trim();
            price.EffectiveDate = request.EffectiveDate;
            price.IsPublished = request.IsPublished;
            await _service.Context.SaveChangesAsync(cancellationToken);
            return price.Id;
        }
    }
}

public class UpsertAgriInputPriceCommandValidator : AbstractValidator<UpsertAgriInputPriceCommand>
{
    public UpsertAgriInputPriceCommandValidator()
    {
        RuleFor(x => x.Type).IsInEnum();
        RuleFor(x => x.Branch).IsInEnum().When(x => x.Branch is not null);
        RuleFor(x => x.NameEn).NotEmpty().MaximumLength(200);
        RuleFor(x => x.NameBn).NotEmpty().MaximumLength(200);
        RuleFor(x => x.UnitEn).NotEmpty().MaximumLength(60);
        RuleFor(x => x.UnitBn).NotEmpty().MaximumLength(60);
        RuleFor(x => x.MinPrice).GreaterThanOrEqualTo(0).LessThan(100_000_000);
        RuleFor(x => x.MaxPrice).GreaterThanOrEqualTo(x => x.MinPrice).LessThan(100_000_000);
        RuleFor(x => x.NoteEn).MaximumLength(4000);
        RuleFor(x => x.NoteBn).MaximumLength(4000);
        RuleFor(x => x.Source).MaximumLength(200);
        RuleFor(x => x.EffectiveDate).NotEmpty();
    }
}

public class DeleteAgriInputPriceCommand : IRequest<bool>
{
    public Guid Id { get; set; }

    public class Handler : IRequestHandler<DeleteAgriInputPriceCommand, bool>
    {
        private readonly ICoreService _service;
        public Handler(ICoreService service) => _service = service;

        public async Task<bool> Handle(DeleteAgriInputPriceCommand request, CancellationToken cancellationToken)
        {
            var price = await _service.Context.AgriInputPrices.FirstOrDefaultAsync(p => p.Id == request.Id, cancellationToken)
                        ?? throw new NotFoundException(ErrorMessages.InputPriceNotFound);
            _service.Context.AgriInputPrices.Remove(price); // soft delete
            await _service.Context.SaveChangesAsync(cancellationToken);
            return true;
        }
    }
}
