using Microsoft.EntityFrameworkCore;
using OrganicOption.Application.ApplicationLogic.TopLogic;
using OrganicOption.Application.Common;
using OrganicOption.Common.Contracts;
using OrganicOption.Common.Settings;
using OrganicOption.Domain.Entities;
using OrganicOption.Domain.Enums;
using OrganicOption.Shared.Exceptions;

namespace OrganicOption.Application.Services;

public enum AgreementState
{
    /// <summary>Nothing valid is signed: the shop cannot sell, the rider cannot go online (BR-86).</summary>
    Unsigned = 1,
    /// <summary>Work goes on, but a new percent or text waits for a signature.</summary>
    Due = 2,
    Signed = 3
}

/// <summary>Percent, text and signature of one shop or rider at this moment.</summary>
public sealed class AgreementStanding
{
    public required decimal Percent { get; init; }
    public required DateTimeOffset PercentFrom { get; init; }
    /// <summary>A change that is set but has not begun.</summary>
    public CommissionTerm? Planned { get; init; }
    /// <summary>The newest published text: this is what the person reads and signs.</summary>
    public required AgreementText Text { get; init; }
    public required AgreementState State { get; init; }
    /// <summary>While <see cref="AgreementState.Due"/>: the moment from which the old signature is no longer enough (null = no hurry).</summary>
    public DateTimeOffset? SignBy { get; init; }
    public Guid? LastSignedId { get; init; }
    /// <summary>BR-107: the shop of a hub: always 100 % for the platform, nothing to sign and nothing to change.</summary>
    public bool IsFixed { get; init; }
    public decimal PercentToSign => Planned?.Percent ?? Percent;
    public DateTimeOffset PercentToSignFrom => Planned?.ValidFrom ?? PercentFrom;
}

/// <summary>BR-86: commission percent per shop, delivery share per rider, and the agreement both rest on.</summary>
public interface IAgreements
{
    /// <summary>The shop's commission or the rider's share (%) at <paramref name="at"/>.</summary>
    Task<decimal> PercentAsync(AgreementParty party, Guid ownerId, DateTimeOffset at, CancellationToken cancellationToken);

    /// <summary>The commission (%) that counts for an order of this shop: the agreed one, for one of the best shops less <c>Top.ShopCommissionOff</c> (BR-108).</summary>
    Task<decimal> OrderPercentAsync(Guid shopId, DateTimeOffset at, CancellationToken cancellationToken);

    /// <summary>Gives a new shop or rider the percent of the platform settings (added to the context, saved by the caller).</summary>
    Task AddFirstTermAsync(AgreementParty party, Guid ownerId, CancellationToken cancellationToken);

    /// <summary>Sets a percent from <paramref name="from"/> on; a change that has not begun yet is withdrawn. Saved by the caller.</summary>
    Task ChangePercentAsync(AgreementParty party, Guid ownerId, decimal percent, DateTimeOffset from, string? note, CancellationToken cancellationToken);

    Task<AgreementStanding> StandingAsync(AgreementParty party, Guid ownerId, CancellationToken cancellationToken);

    /// <summary>Whether the shop may sell or the rider go online.</summary>
    Task<bool> MayWorkAsync(AgreementParty party, Guid ownerId, CancellationToken cancellationToken);

    /// <summary>403 with a clear message when <see cref="MayWorkAsync"/> is false.</summary>
    Task EnsureSignedAsync(AgreementParty party, Guid ownerId, CancellationToken cancellationToken);
}

public sealed class Agreements : IAgreements
{
    /// <summary>BR-107: what a hub shop sells belongs to the platform.</summary>
    public const decimal HubShopPercent = 100;

    private readonly ICoreDbContext _context;
    private readonly IPlatformSettings _settings;

    public Agreements(ICoreDbContext context, IPlatformSettings settings)
    {
        _context = context;
        _settings = settings;
    }

    /// <summary>More commission is worse for a farmer, a smaller share is worse for a rider.</summary>
    public static bool IsWorse(AgreementParty party, decimal next, decimal current) =>
        party == AgreementParty.Farmer ? next > current : next < current;

    public async Task<decimal> PercentAsync(AgreementParty party, Guid ownerId, DateTimeOffset at, CancellationToken cancellationToken) =>
        await IsHubShopAsync(party, ownerId, cancellationToken) ? HubShopPercent
        : await Terms(party, ownerId).Where(t => t.ValidFrom <= at)
            .OrderByDescending(t => t.ValidFrom).ThenByDescending(t => t.CreatedDateTime)
            .Select(t => (decimal?)t.Percent).FirstOrDefaultAsync(cancellationToken)
        ?? await StartPercentAsync(party, cancellationToken);

    public async Task<decimal> OrderPercentAsync(Guid shopId, DateTimeOffset at, CancellationToken cancellationToken) => TopRules.Commission(
        await PercentAsync(AgreementParty.Farmer, shopId, at, cancellationToken),
        await _context.Shops.Where(s => s.Id == shopId).Select(s => s.TopUntil).FirstOrDefaultAsync(cancellationToken),
        await _settings.GetAsync(cancellationToken), BangladeshTime.DayOf(at));

    public async Task AddFirstTermAsync(AgreementParty party, Guid ownerId, CancellationToken cancellationToken)
    {
        if (await IsHubShopAsync(party, ownerId, cancellationToken) || await Terms(party, ownerId).AnyAsync(cancellationToken)) return;
        Add(party, ownerId, await StartPercentAsync(party, cancellationToken), DateTimeOffset.UtcNow, null);
    }

    public async Task ChangePercentAsync(AgreementParty party, Guid ownerId, decimal percent, DateTimeOffset from, string? note, CancellationToken cancellationToken)
    {
        if (await IsHubShopAsync(party, ownerId, cancellationToken)) return;
        var now = DateTimeOffset.UtcNow;
        foreach (var planned in await Terms(party, ownerId).AsTracking().Where(t => t.ValidFrom > now).ToListAsync(cancellationToken))
            planned.WithdrawnAt = now;
        if (percent != await PercentAsync(party, ownerId, now, cancellationToken) || !await Terms(party, ownerId).AnyAsync(cancellationToken))
            Add(party, ownerId, percent, from, note);
    }

    public async Task<AgreementStanding> StandingAsync(AgreementParty party, Guid ownerId, CancellationToken cancellationToken)
    {
        var now = DateTimeOffset.UtcNow;
        var terms = await Terms(party, ownerId).AsNoTracking()
            .OrderByDescending(t => t.ValidFrom).ThenByDescending(t => t.CreatedDateTime).ToListAsync(cancellationToken);
        var current = terms.FirstOrDefault(t => t.ValidFrom <= now);
        var planned = terms.FirstOrDefault(t => t.ValidFrom > now);
        var percent = current?.Percent ?? await StartPercentAsync(party, cancellationToken);

        var texts = await _context.AgreementTexts.AsNoTracking().Where(t => t.Party == party && t.PublishedAt != null)
            .OrderByDescending(t => t.Version).ToListAsync(cancellationToken);
        var newest = texts.First();
        if (await IsHubShopAsync(party, ownerId, cancellationToken))
            return new AgreementStanding { Percent = HubShopPercent, PercentFrom = now, Text = newest, State = AgreementState.Signed, IsFixed = true };
        var needed = texts.FirstOrDefault(t => t.ValidFrom <= now)?.Version ?? 0;

        var last = await Signed(party, ownerId).OrderByDescending(s => s.SignedAt)
            .Select(s => new { s.Id, s.Version, s.Percent }).FirstOrDefaultAsync(cancellationToken);
        var works = last is not null && last.Version >= needed && !IsWorse(party, percent, last.Percent);
        var complete = works && last!.Version == newest.Version && last.Percent == (planned?.Percent ?? percent);

        DateTimeOffset? signBy = null;
        if (works && !complete)
        {
            if (last!.Version < newest.Version) signBy = newest.ValidFrom;
            if (planned is not null && IsWorse(party, planned.Percent, last.Percent) && !(signBy < planned.ValidFrom)) signBy = planned.ValidFrom;
        }

        return new AgreementStanding
        {
            Percent = percent, PercentFrom = current?.ValidFrom ?? now, Planned = planned, Text = newest, LastSignedId = last?.Id, SignBy = signBy,
            State = !works ? AgreementState.Unsigned : complete ? AgreementState.Signed : AgreementState.Due
        };
    }

    public async Task<bool> MayWorkAsync(AgreementParty party, Guid ownerId, CancellationToken cancellationToken) =>
        !(await _settings.GetAsync(cancellationToken)).AgreementRequired
        || (await StandingAsync(party, ownerId, cancellationToken)).State != AgreementState.Unsigned;

    public async Task EnsureSignedAsync(AgreementParty party, Guid ownerId, CancellationToken cancellationToken)
    {
        if (!await MayWorkAsync(party, ownerId, cancellationToken))
            throw new ForbiddenException(party == AgreementParty.Farmer ? ErrorMessages.AgreementNeededToSell : ErrorMessages.AgreementNeededToRide);
    }

    private Task<bool> IsHubShopAsync(AgreementParty party, Guid ownerId, CancellationToken cancellationToken) => party == AgreementParty.Farmer
        ? _context.Shops.AnyAsync(s => s.Id == ownerId && s.OwnHubId != null, cancellationToken)
        : Task.FromResult(false);

    private async Task<decimal> StartPercentAsync(AgreementParty party, CancellationToken cancellationToken)
    {
        var settings = await _settings.GetAsync(cancellationToken);
        return party == AgreementParty.Farmer ? settings.CommissionFarmerPercent : settings.CommissionRiderSharePercent;
    }

    private void Add(AgreementParty party, Guid ownerId, decimal percent, DateTimeOffset from, string? note) =>
        _context.CommissionTerms.Add(new CommissionTerm
        {
            Id = Guid.NewGuid(), ShopId = party == AgreementParty.Farmer ? ownerId : null, RiderId = party == AgreementParty.Rider ? ownerId : null,
            Percent = percent, ValidFrom = from, Note = string.IsNullOrWhiteSpace(note) ? null : note.Trim()
        });

    private IQueryable<CommissionTerm> Terms(AgreementParty party, Guid ownerId) => _context.CommissionTerms
        .Where(t => t.WithdrawnAt == null && (party == AgreementParty.Farmer ? t.ShopId == ownerId : t.RiderId == ownerId));

    private IQueryable<SignedAgreement> Signed(AgreementParty party, Guid ownerId) => _context.SignedAgreements.AsNoTracking()
        .Where(s => party == AgreementParty.Farmer ? s.ShopId == ownerId : s.RiderId == ownerId);
}
