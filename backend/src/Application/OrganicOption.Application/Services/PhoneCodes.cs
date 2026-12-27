using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using OrganicOption.Application.Common;
using OrganicOption.Common.Contracts;
using OrganicOption.Common.Settings;
using OrganicOption.Domain.Entities;
using OrganicOption.Domain.Enums;
using OrganicOption.Shared.Exceptions;

namespace OrganicOption.Application.Services;

/// <summary>BR-130: codes by SMS. Six digits, five minutes, five tries, one a minute, and a limit for each number and address a day.</summary>
public interface IPhoneCodes
{
    /// <param name="send">False: nothing is sent (no account has this number), but the caller sees no difference.</param>
    Task SendAsync(string phoneNumber, PhoneCodePurpose purpose, Guid? userId, AppType app, string locale, bool send, CancellationToken cancellationToken);
    /// <summary>Uses the code up. Throws when it is wrong, over or was tried too often.</summary>
    Task<PhoneCode> UseAsync(string phoneNumber, PhoneCodePurpose purpose, Guid? userId, string code, CancellationToken cancellationToken);
    /// <summary>A key for the next step (name, app) after a right code, so nobody needs a second SMS. It works for 15 minutes.</summary>
    Task<string> GiveKeyAsync(PhoneCode code, CancellationToken cancellationToken);
    Task<PhoneCode> UseKeyAsync(string key, CancellationToken cancellationToken);
    /// <summary>What the key was used for did not work: it can be used again.</summary>
    Task ReleaseKeyAsync(Guid id, CancellationToken cancellationToken);
}

public sealed class PhoneCodes : IPhoneCodes
{
    public const int MaxTries = 5;
    public const int PauseSeconds = 60;
    public static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(5);
    private static readonly TimeSpan KeyLifetime = TimeSpan.FromMinutes(15);

    private readonly ICoreService _service;
    private readonly ICodeHasher _hasher;
    private readonly ISmsOutbox _sms;
    private readonly IPlatformSettings _settings;
    private readonly ITransactionRunner _transactions;

    public PhoneCodes(ICoreService service, ICodeHasher hasher, ISmsOutbox sms, IPlatformSettings settings, ITransactionRunner transactions)
    {
        _service = service;
        _hasher = hasher;
        _sms = sms;
        _settings = settings;
        _transactions = transactions;
    }

    public async Task SendAsync(string phoneNumber, PhoneCodePurpose purpose, Guid? userId, AppType app, string locale, bool send, CancellationToken cancellationToken)
    {
        var settings = await _settings.GetAsync(cancellationToken);
        var code = RandomNumberGenerator.GetInt32(1_000_000).ToString("000000");
        var row = await _transactions.RunAsync(async ct =>
        {
            // One after the other for a number, so two taps cannot send two SMS.
            await _service.Context.Database.ExecuteSqlAsync($"SELECT pg_advisory_xact_lock(hashtextextended({phoneNumber}, 130))", ct);
            var now = DateTimeOffset.UtcNow;
            var day = now.AddHours(-24);
            var earlier = _service.Context.PhoneCodes.Where(c => c.PhoneNumber == phoneNumber && c.CreatedDateTime > day);
            if (await earlier.MaxAsync(c => (DateTimeOffset?)c.CreatedDateTime, ct) is { } last && now - last < TimeSpan.FromSeconds(PauseSeconds))
                throw new BadRequestException(ErrorMessages.CodeTooSoon(Math.Max(1, PauseSeconds - (int)(now - last).TotalSeconds)));
            if (await earlier.CountAsync(ct) >= settings.SmsCodesPerNumber) throw new BadRequestException(ErrorMessages.TooManyCodes);
            var address = _service.UserIPAddress;
            if (address is not null && await _service.Context.PhoneCodes.CountAsync(c => c.IpAddress == address && c.CreatedDateTime > day, ct) >= settings.SmsCodesPerAddress)
                throw new BadRequestException(ErrorMessages.TooManyCodes);

            var entity = new PhoneCode
            {
                Id = Guid.NewGuid(), PhoneNumber = phoneNumber, Purpose = purpose, UserId = userId, AppType = app, ExpiresAt = now + Lifetime, IpAddress = address, CreatedDateTime = now
            };
            entity.CodeHash = _hasher.Hash(entity.Id.ToString("N"), code);
            _service.Context.PhoneCodes.Add(entity);
            await _service.Context.SaveChangesAsync(ct);
            return entity;
        }, cancellationToken);

        if (!send || await _sms.SendCodeAsync(phoneNumber, userId, code, locale, cancellationToken)) return;
        // Not sent: the person may try again at once.
        await _service.Context.PhoneCodes.Where(c => c.Id == row.Id).ExecuteDeleteAsync(cancellationToken);
        throw new ServiceUnavailableException(ErrorMessages.SmsNotSent);
    }

    public async Task<PhoneCode> UseAsync(string phoneNumber, PhoneCodePurpose purpose, Guid? userId, string code, CancellationToken cancellationToken)
    {
        var row = await _service.Context.PhoneCodes.AsNoTracking().Where(c => c.PhoneNumber == phoneNumber && c.Purpose == purpose && c.UserId == userId)
            .OrderByDescending(c => c.CreatedDateTime).FirstOrDefaultAsync(cancellationToken) ?? throw new BadRequestException(ErrorMessages.CodeWrong);
        var now = DateTimeOffset.UtcNow;
        // Counted before it is compared: many guesses at the same moment are still five in all.
        var mayTry = await _service.Context.PhoneCodes.Where(c => c.Id == row.Id && c.UsedAt == null && c.ExpiresAt > now && c.Tries < MaxTries)
            .ExecuteUpdateAsync(s => s.SetProperty(c => c.Tries, c => c.Tries + 1), cancellationToken) == 1;
        if (!mayTry) throw new BadRequestException(ErrorMessages.CodeOver);
        if (!CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(row.CodeHash), Encoding.ASCII.GetBytes(_hasher.Hash(row.Id.ToString("N"), Digits(code)))))
            throw new BadRequestException(ErrorMessages.CodeWrong);
        var used = await _service.Context.PhoneCodes.Where(c => c.Id == row.Id && c.UsedAt == null).ExecuteUpdateAsync(s => s.SetProperty(c => c.UsedAt, now), cancellationToken);
        return used == 1 ? row : throw new BadRequestException(ErrorMessages.CodeOver);
    }

    public async Task<string> GiveKeyAsync(PhoneCode code, CancellationToken cancellationToken)
    {
        var key = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        var hash = _hasher.Hash("key", key);
        var until = DateTimeOffset.UtcNow + KeyLifetime;
        await _service.Context.PhoneCodes.Where(c => c.Id == code.Id).ExecuteUpdateAsync(s => s.SetProperty(c => c.KeyHash, hash).SetProperty(c => c.KeyExpiresAt, until), cancellationToken);
        return key;
    }

    public async Task<PhoneCode> UseKeyAsync(string key, CancellationToken cancellationToken)
    {
        var hash = _hasher.Hash("key", key);
        var now = DateTimeOffset.UtcNow;
        var used = await _service.Context.PhoneCodes.Where(c => c.KeyHash == hash && c.KeyUsedAt == null && c.KeyExpiresAt > now)
            .ExecuteUpdateAsync(s => s.SetProperty(c => c.KeyUsedAt, now), cancellationToken);
        return used == 1 ? await _service.Context.PhoneCodes.AsNoTracking().FirstAsync(c => c.KeyHash == hash, cancellationToken) : throw new BadRequestException(ErrorMessages.CodeOver);
    }

    public Task ReleaseKeyAsync(Guid id, CancellationToken cancellationToken) =>
        _service.Context.PhoneCodes.Where(c => c.Id == id).ExecuteUpdateAsync(s => s.SetProperty(c => c.KeyUsedAt, (DateTimeOffset?)null), cancellationToken);

    /// <summary>Bangla digits work as well.</summary>
    private static string Digits(string code) => string.Concat(code.Where(c => !char.IsWhiteSpace(c)).Select(c => c is >= '০' and <= '৯' ? (char)('0' + (c - '০')) : c));
}
