using System.Text.Json.Serialization;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using OrganicOption.Application.ApplicationLogic.ReportLogic;
using OrganicOption.Application.Common;
using OrganicOption.Application.Services;
using OrganicOption.Common.Contracts;
using OrganicOption.Common.Settings;
using OrganicOption.Domain.Entities;
using OrganicOption.Domain.Enums;
using OrganicOption.Shared.Exceptions;
using OrganicOption.Shared.Mediator;

namespace OrganicOption.Application.ApplicationLogic.AgreementLogic;

// ------------------------------------------------------------------ models

public class SignedAgreementListModel
{
    public Guid Id { get; set; }
    public int Version { get; set; }
    public decimal Percent { get; set; }
    public string SignerName { get; set; } = string.Empty;
    public DateTimeOffset SignedAt { get; set; }
}

/// <summary>A signed agreement exactly as it was read and signed.</summary>
public class SignedAgreementModel : SignedAgreementListModel
{
    public AgreementParty Party { get; set; }
    /// <summary>The shop id or rider id the agreement belongs to.</summary>
    public Guid OwnerId { get; set; }
    public string BusinessName { get; set; } = string.Empty;
    public string Locale { get; set; } = "en";
    public string Title { get; set; } = string.Empty;
    public string Body { get; set; } = string.Empty;
    public DateTimeOffset PercentFrom { get; set; }
    public string? IpAddress { get; set; }
    /// <summary>PNG picture of the signature.</summary>
    public byte[] Signature { get; set; } = [];
}

/// <summary>The agreement page of the farmer and rider app: own percent, the text to read, and what is signed.</summary>
public class MyAgreementModel
{
    public AgreementParty Party { get; set; }
    public Guid OwnerId { get; set; }
    public string BusinessName { get; set; } = string.Empty;
    public string SignerName { get; set; } = string.Empty;
    public AgreementState State { get; set; }
    /// <summary>True while selling / going online is blocked until the person signs.</summary>
    public bool IsBlocked { get; set; }
    public DateTimeOffset? SignBy { get; set; }
    /// <summary>Commission of the shop, or the rider's share of the delivery charge.</summary>
    public decimal Percent { get; set; }
    /// <summary>BR-107: the shop of a hub: its sales belong to the platform, there is no agreement to read or sign (title and body are empty).</summary>
    public bool IsFixed { get; set; }
    public decimal? PlannedPercent { get; set; }
    public DateTimeOffset? PlannedFrom { get; set; }
    /// <summary>What a signature now stands for; sent back with it.</summary>
    public decimal PercentToSign { get; set; }
    public int Version { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Body { get; set; } = string.Empty;
    public IReadOnlyList<SignedAgreementListModel> Signed { get; set; } = [];
}

/// <summary>The shop or rider profile an agreement belongs to.</summary>
internal sealed record AgreementOwner(AgreementParty Party, Guid Id, Guid UserId, string BusinessName, string PersonName, bool IsApproved);

internal static class AgreementRules
{
    public static string Percent(decimal percent, bool bangla) =>
        BangladeshTime.Digits(percent.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture), bangla);

    public static string Title(AgreementText text, bool bangla) => bangla ? text.TitleBn : text.TitleEn;

    public static string Body(AgreementText text, bool bangla, string name, string business, decimal percent) =>
        (bangla ? text.BodyBn : text.BodyEn)
            .Replace("{name}", name).Replace("{business}", business).Replace("{percent}", Percent(percent, bangla))
            .Replace("{date}", BangladeshTime.Day(BangladeshTime.Today.ToDateTime(TimeOnly.MinValue), bangla));

    /// <summary>The caller's shop or rider profile; null while onboarding has not come that far.</summary>
    public static async Task<AgreementOwner?> MineAsync(ICoreService service, AgreementParty party, CancellationToken cancellationToken)
    {
        var userId = service.CurrentUserId;
        return party == AgreementParty.Farmer
            ? await Shops(service, s => s.OwnerUserId == userId).FirstOrDefaultAsync(cancellationToken)
            : await Riders(service, r => r.UserId == userId && r.NationalId != null).FirstOrDefaultAsync(cancellationToken);
    }

    public static async Task<AgreementOwner> OwnerAsync(ICoreService service, AgreementParty party, Guid id, CancellationToken cancellationToken) =>
        party == AgreementParty.Farmer
            ? await Shops(service, s => s.Id == id).FirstOrDefaultAsync(cancellationToken) ?? throw new NotFoundException(ErrorMessages.ShopNotFound)
            : await Riders(service, r => r.Id == id).FirstOrDefaultAsync(cancellationToken) ?? throw new NotFoundException(ErrorMessages.RiderNotFound);

    private static IQueryable<AgreementOwner> Shops(ICoreService service, System.Linq.Expressions.Expression<Func<Shop, bool>> filter) =>
        service.Context.Shops.AsNoTracking().Where(filter)
            .Select(s => new AgreementOwner(AgreementParty.Farmer, s.Id, s.OwnerUserId, s.Name, s.Owner!.FirstName + " " + s.Owner.LastName,
                service.Context.FarmerProfiles.Any(f => f.UserId == s.OwnerUserId && f.VerificationStatus == VerificationStatus.Approved)));

    private static IQueryable<AgreementOwner> Riders(ICoreService service, System.Linq.Expressions.Expression<Func<RiderProfile, bool>> filter) =>
        service.Context.RiderProfiles.AsNoTracking().Where(filter)
            .Select(r => new AgreementOwner(AgreementParty.Rider, r.Id, r.UserId, r.User!.FirstName + " " + r.User.LastName,
                r.User.FirstName + " " + r.User.LastName, r.VerificationStatus == VerificationStatus.Approved));

    public static IQueryable<SignedAgreement> SignedBy(ICoreService service, AgreementParty party, Guid ownerId) => service.Context.SignedAgreements.AsNoTracking()
        .Where(s => party == AgreementParty.Farmer ? s.ShopId == ownerId : s.RiderId == ownerId);

    public static readonly System.Linq.Expressions.Expression<Func<SignedAgreement, SignedAgreementListModel>> ToListItem = s => new SignedAgreementListModel
    {
        Id = s.Id, Version = s.Version, Percent = s.Percent, SignerName = s.SignerName, SignedAt = s.SignedAt
    };
}

// ------------------------------------------------------------------ read

/// <summary>Null (HTTP 204) while the farmer has no shop or the rider no profile yet.</summary>
public class GetMyAgreementQuery : IRequest<MyAgreementModel?>
{
    public AgreementParty Party { get; set; }

    public class Handler : IRequestHandler<GetMyAgreementQuery, MyAgreementModel?>
    {
        private readonly ICoreService _service;
        private readonly IAgreements _agreements;
        private readonly IPlatformSettings _settings;

        public Handler(ICoreService service, IAgreements agreements, IPlatformSettings settings)
        {
            _service = service;
            _agreements = agreements;
            _settings = settings;
        }

        public async Task<MyAgreementModel?> Handle(GetMyAgreementQuery request, CancellationToken cancellationToken)
        {
            if (await AgreementRules.MineAsync(_service, request.Party, cancellationToken) is not { } owner) return null;
            var bangla = _service.CurrentLocale == "bn";
            var standing = await _agreements.StandingAsync(owner.Party, owner.Id, cancellationToken);
            return new MyAgreementModel
            {
                Party = owner.Party, OwnerId = owner.Id, BusinessName = owner.BusinessName.Trim(), SignerName = owner.PersonName.Trim(),
                State = standing.State, SignBy = standing.SignBy,
                IsBlocked = standing.State == AgreementState.Unsigned && (await _settings.GetAsync(cancellationToken)).AgreementRequired,
                Percent = standing.Percent, IsFixed = standing.IsFixed, PlannedPercent = standing.Planned?.Percent, PlannedFrom = standing.Planned?.ValidFrom,
                PercentToSign = standing.PercentToSign, Version = standing.Text.Version, Title = standing.IsFixed ? string.Empty : AgreementRules.Title(standing.Text, bangla),
                Body = standing.IsFixed ? string.Empty
                    : AgreementRules.Body(standing.Text, bangla, owner.PersonName.Trim(), owner.BusinessName.Trim(), standing.PercentToSign),
                Signed = await AgreementRules.SignedBy(_service, owner.Party, owner.Id).OrderByDescending(s => s.SignedAt)
                    .Select(AgreementRules.ToListItem).ToListAsync(cancellationToken)
            };
        }
    }
}

/// <summary>One signed agreement: only for the person who signed it and for admins; anybody else gets 404.</summary>
public class GetSignedAgreementQuery : IRequest<SignedAgreementModel>
{
    public Guid Id { get; set; }

    public class Handler : IRequestHandler<GetSignedAgreementQuery, SignedAgreementModel>
    {
        private readonly ICoreService _service;
        private readonly IFileStorage _files;

        public Handler(ICoreService service, IFileStorage files)
        {
            _service = service;
            _files = files;
        }

        public async Task<SignedAgreementModel> Handle(GetSignedAgreementQuery request, CancellationToken cancellationToken)
        {
            var signed = await _service.Context.SignedAgreements.AsNoTracking().FirstOrDefaultAsync(s => s.Id == request.Id, cancellationToken);
            if (signed is null || (!_service.IsAdmin && signed.SignedBy != _service.CurrentUserId))
                throw new NotFoundException(ErrorMessages.AgreementNotFound);
            return new SignedAgreementModel
            {
                Id = signed.Id, Party = signed.ShopId is null ? AgreementParty.Rider : AgreementParty.Farmer, OwnerId = (signed.ShopId ?? signed.RiderId)!.Value,
                BusinessName = signed.BusinessName, Locale = signed.Locale, Title = signed.Title, Body = signed.Body, Version = signed.Version,
                Percent = signed.Percent, PercentFrom = signed.PercentFrom, SignerName = signed.SignerName, SignedAt = signed.SignedAt,
                IpAddress = signed.IpAddress, Signature = await _files.ReadAsync(signed.SignatureUrl, cancellationToken)
            };
        }
    }
}

public class ExportSignedAgreementQuery : IRequest<ReportFile>
{
    public Guid Id { get; set; }

    public class Handler : IRequestHandler<ExportSignedAgreementQuery, ReportFile>
    {
        private readonly IMediator _mediator;
        private readonly IAgreementPdfRenderer _pdf;

        public Handler(IMediator mediator, IAgreementPdfRenderer pdf)
        {
            _mediator = mediator;
            _pdf = pdf;
        }

        public async Task<ReportFile> Handle(ExportSignedAgreementQuery request, CancellationToken cancellationToken)
        {
            var signed = await _mediator.Send(new GetSignedAgreementQuery { Id = request.Id }, cancellationToken);
            var bangla = signed.Locale == "bn";
            var farmer = signed.Party == AgreementParty.Farmer;
            string T(string en, string bn) => bangla ? bn : en;
            string N(int number) => BangladeshTime.Digits(number.ToString(System.Globalization.CultureInfo.InvariantCulture), bangla);
            string Day(DateTimeOffset at) => BangladeshTime.Day(at.ToOffset(BangladeshTime.Offset).DateTime, bangla);

            var facts = new List<(string, string)>
            {
                (farmer ? T("Shop", "দোকান") : T("Rider", "রাইডার"), signed.BusinessName),
                (farmer ? T("Commission", "কমিশন") : T("Rider's share of the delivery charge", "ডেলিভারি চার্জে রাইডারের অংশ"),
                    AgreementRules.Percent(signed.Percent, bangla) + "%"),
                (T("Valid from", "কার্যকর"), Day(signed.PercentFrom > signed.SignedAt ? signed.PercentFrom : signed.SignedAt)),
                (T("Text version", "সংস্করণ"), N(signed.Version)),
                (farmer ? T("Shop ID", "দোকানের আইডি") : T("Rider ID", "রাইডারের আইডি"), signed.OwnerId.ToString())
            };
            var lines = new List<string>
            {
                signed.SignerName,
                T("Signed in the app on ", "অ্যাপে স্বাক্ষরের সময়: ") + Day(signed.SignedAt) + ", " + BangladeshTime.Format(signed.SignedAt, bangla).Split(", ", 2)[1],
                T("Agreement ID: ", "চুক্তির আইডি: ") + signed.Id
            };
            if (signed.IpAddress is not null) lines.Add(T("Internet address: ", "ইন্টারনেট ঠিকানা: ") + signed.IpAddress);

            var content = _pdf.Render(new AgreementPdf
            {
                Title = signed.Title, Facts = facts, Body = signed.Body, Signature = signed.Signature,
                SignatureLabel = T("Signature", "স্বাক্ষর"), SignatureLines = lines,
                PageText = (page, of) => T($"Page {page} of {of}", $"পৃষ্ঠা {N(page)} / {N(of)}")
            });
            return new ReportFile(content, "application/pdf", $"agreement-{(farmer ? "shop" : "rider")}-v{signed.Version}-{BangladeshTime.DayOf(signed.SignedAt):yyyy-MM-dd}.pdf");
        }
    }
}

// ------------------------------------------------------------------ sign

public class SignAgreementCommand : IRequest<Guid>
{
    [JsonIgnore] public AgreementParty Party { get; set; }
    /// <summary>Version and percent the person has read; 409 when something changed meanwhile.</summary>
    public int Version { get; set; }
    public decimal Percent { get; set; }
    public string FullName { get; set; } = string.Empty;
    /// <summary>PNG picture of the drawn signature.</summary>
    public byte[] Signature { get; set; } = [];
    public bool Accepted { get; set; }

    public class Handler : IRequestHandler<SignAgreementCommand, Guid>
    {
        private readonly ICoreService _service;
        private readonly IAgreements _agreements;
        private readonly IFileStorage _files;
        private readonly IAgreementPdfRenderer _pdf;
        private readonly INotificationService _notifications;

        public Handler(ICoreService service, IAgreements agreements, IFileStorage files, IAgreementPdfRenderer pdf, INotificationService notifications)
        {
            _service = service;
            _agreements = agreements;
            _files = files;
            _pdf = pdf;
            _notifications = notifications;
        }

        public async Task<Guid> Handle(SignAgreementCommand request, CancellationToken cancellationToken)
        {
            await _service.GetActiveProfileAsync(cancellationToken);
            var owner = await AgreementRules.MineAsync(_service, request.Party, cancellationToken)
                        ?? throw new BadRequestException(request.Party == AgreementParty.Farmer ? ErrorMessages.AgreementNeedsShop : ErrorMessages.RiderProfileRequired);
            var standing = await _agreements.StandingAsync(owner.Party, owner.Id, cancellationToken);
            if (standing.IsFixed) throw new BadRequestException(ErrorMessages.HubShopNoAgreement);
            if (request.Version != standing.Text.Version || request.Percent != standing.PercentToSign)
                throw new ConflictException(ErrorMessages.AgreementChanged);
            if (standing.State == AgreementState.Signed) return standing.LastSignedId!.Value; // pressed twice
            if (!_pdf.IsSignature(request.Signature))
                throw new ValidationException(nameof(Signature), ErrorMessages.SignatureNeeded);

            var bangla = _service.CurrentLocale == "bn";
            var name = request.FullName.Trim();
            using var picture = new MemoryStream(request.Signature);
            var file = await _files.SaveAsync(picture, "signature.png", "image/png", PrivateFolders.Signatures, cancellationToken);
            var signed = new SignedAgreement
            {
                Id = Guid.NewGuid(), ShopId = owner.Party == AgreementParty.Farmer ? owner.Id : null, RiderId = owner.Party == AgreementParty.Rider ? owner.Id : null,
                TextId = standing.Text.Id, Version = standing.Text.Version, Percent = standing.PercentToSign, PercentFrom = standing.PercentToSignFrom,
                Locale = bangla ? "bn" : "en", Title = AgreementRules.Title(standing.Text, bangla), BusinessName = owner.BusinessName.Trim(),
                Body = AgreementRules.Body(standing.Text, bangla, name, owner.BusinessName.Trim(), standing.PercentToSign),
                SignerName = name, SignedBy = owner.UserId, SignedAt = DateTimeOffset.UtcNow, IpAddress = _service.UserIPAddress, SignatureUrl = file.Url
            };
            _service.Context.SignedAgreements.Add(signed);

            if (owner.Party == AgreementParty.Farmer)
            {
                var shop = await _service.Context.Shops.FirstAsync(s => s.Id == owner.Id, cancellationToken);
                if (shop.AgreementPausedAt is not null)
                {
                    shop.AgreementPausedAt = null;
                    shop.IsOpen = true;
                }
            }
            await _notifications.QueueAsync(new NotificationRequest(owner.UserId, NotificationType.AgreementSigned,
                new object?[] { signed.Version, signed.Percent }, "/agreement", nameof(SignedAgreement), signed.Id), cancellationToken);
            try
            {
                await _service.Context.SaveChangesAsync(cancellationToken);
            }
            catch
            {
                await _files.DeleteAsync(file.Url, CancellationToken.None);
                throw;
            }
            await _notifications.DispatchPendingAsync(cancellationToken);
            return signed.Id;
        }
    }
}

public class SignAgreementCommandValidator : AbstractValidator<SignAgreementCommand>
{
    /// <summary>A drawn signature is a few kilobytes.</summary>
    public const int MaxSignatureBytes = 300 * 1024;

    public SignAgreementCommandValidator()
    {
        RuleFor(x => x.FullName).NotEmpty().MinimumLength(3).MaximumLength(150);
        RuleFor(x => x.Accepted).Equal(true).WithMessage(ErrorMessages.AgreementNotAccepted);
        RuleFor(x => x.Signature).Must(s => s is { Length: > 0 and <= MaxSignatureBytes }).WithMessage(ErrorMessages.SignatureNeeded);
    }
}
