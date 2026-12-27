using Microsoft.Extensions.Logging;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using OrganicOption.Application.Common;
using OrganicOption.Common.Contracts;
using OrganicOption.Domain.Common;
using OrganicOption.Domain.Entities;
using OrganicOption.Domain.Enums;
using OrganicOption.Shared.Exceptions;
using OrganicOption.Shared.Mediator;
using OrganicOption.Shared.Models;

namespace OrganicOption.Application.ApplicationLogic.ProfileLogic;

// ------------------------------------------------------------------ models

public class AddressModel
{
    public string? Division { get; set; }
    public string? District { get; set; }
    public string? Upazila { get; set; }
    public string? Area { get; set; }
    public string? AddressLine { get; set; }
    public string? PostCode { get; set; }

    public PostalAddress ToEntity() => new()
    {
        Division = Division?.Trim(), District = District?.Trim(), Upazila = Upazila?.Trim(),
        Area = Area?.Trim(), AddressLine = AddressLine?.Trim(), PostCode = PostCode?.Trim()
    };

    public static AddressModel From(PostalAddress a) => new()
    {
        Division = a.Division, District = a.District, Upazila = a.Upazila, Area = a.Area, AddressLine = a.AddressLine, PostCode = a.PostCode
    };
}

public class AddressModelValidator : AbstractValidator<AddressModel>
{
    public AddressModelValidator()
    {
        RuleFor(x => x.District).NotEmpty().MaximumLength(100);
        RuleFor(x => x.AddressLine).NotEmpty().MaximumLength(300);
        RuleFor(x => x.Division).MaximumLength(100);
        RuleFor(x => x.Upazila).MaximumLength(100);
        RuleFor(x => x.Area).MaximumLength(150);
        RuleFor(x => x.PostCode).MaximumLength(20);
    }
}

public class MyProfileModel
{
    public Guid Id { get; set; }
    public string Email { get; set; } = string.Empty;
    public string FirstName { get; set; } = string.Empty;
    public string LastName { get; set; } = string.Empty;
    public string? PhoneNumber { get; set; }
    /// <summary>BR-130: a code proved the number, so it signs in and is changed with a code only.</summary>
    public bool PhoneVerified { get; set; }
    public bool EmailVerified { get; set; }
    public string? AvatarUrl { get; set; }
    public DateOnly? DateOfBirth { get; set; }
    public string Locale { get; set; } = "en";
    public UserRoles Roles { get; set; }
    public double? Latitude { get; set; }
    public double? Longitude { get; set; }
}

public class UserAddressModel
{
    public Guid Id { get; set; }
    public AddressLabel Label { get; set; }
    public string RecipientName { get; set; } = string.Empty;
    public string PhoneNumber { get; set; } = string.Empty;
    public AddressModel Address { get; set; } = new();
    public double Latitude { get; set; }
    public double Longitude { get; set; }
    public bool IsDefault { get; set; }
}

public class MyProfileMapper : BaseMapper<UserProfile, MyProfileModel>
{
    public override MyProfileModel Map(UserProfile s) => new()
    {
        Id = s.Id, Email = s.Email, FirstName = s.FirstName, LastName = s.LastName, PhoneNumber = s.PhoneNumber,
        PhoneVerified = s.PhoneVerifiedAt is not null, EmailVerified = s.Email.Length > 0 && (s.EmailVerifiedAt is not null || s.UserName == s.Email),
        AvatarUrl = s.AvatarUrl, DateOfBirth = s.DateOfBirth, Locale = s.Locale, Roles = s.Roles,
        Latitude = s.Location?.Latitude(), Longitude = s.Location?.Longitude()
    };
}

public class UserAddressMapper : BaseMapper<UserAddress, UserAddressModel>
{
    public override UserAddressModel Map(UserAddress s) => new()
    {
        Id = s.Id, Label = s.Label, RecipientName = s.RecipientName, PhoneNumber = s.PhoneNumber,
        Address = AddressModel.From(s.Address), Latitude = s.Location.Latitude(), Longitude = s.Location.Longitude(), IsDefault = s.IsDefault
    };
}

// ------------------------------------------------------------------ profile

public class GetMyProfileQuery : IRequest<MyProfileModel>
{
    public class Handler : IRequestHandler<GetMyProfileQuery, MyProfileModel>
    {
        private readonly ICoreService _service;
        private readonly Shared.Contracts.IMapper<UserProfile, MyProfileModel> _mapper;

        public Handler(ICoreService service, Shared.Contracts.IMapper<UserProfile, MyProfileModel> mapper)
        {
            _service = service;
            _mapper = mapper;
        }

        public async Task<MyProfileModel> Handle(GetMyProfileQuery request, CancellationToken cancellationToken)
        {
            var profile = await _service.Context.UserProfiles.AsNoTracking().FirstOrDefaultAsync(u => u.Id == _service.CurrentUserId, cancellationToken)
                          ?? throw new NotFoundException(ErrorMessages.ProfileNotFound);
            return _mapper.Map(profile);
        }
    }
}

public class UpdateMyProfileCommand : IRequest<bool>
{
    public string FirstName { get; set; } = string.Empty;
    public string LastName { get; set; } = string.Empty;
    public string? PhoneNumber { get; set; }
    public DateOnly? DateOfBirth { get; set; }
    public string Locale { get; set; } = Locales.English;

    public class Handler : IRequestHandler<UpdateMyProfileCommand, bool>
    {
        private readonly ICoreService _service;
        private readonly IIdentityProvider _identity;
        private readonly Microsoft.Extensions.Logging.ILogger<Handler> _logger;

        public Handler(ICoreService service, IIdentityProvider identity, Microsoft.Extensions.Logging.ILogger<Handler> logger)
        {
            _service = service;
            _identity = identity;
            _logger = logger;
        }

        public async Task<bool> Handle(UpdateMyProfileCommand request, CancellationToken cancellationToken)
        {
            var profile = await _service.GetActiveProfileAsync(cancellationToken);
            var nameChanged = profile.FirstName != request.FirstName.Trim() || profile.LastName != request.LastName.Trim();
            var localeChanged = profile.Locale != request.Locale;
            // A number that signs in is changed with a code (ConfirmMyNumberCommand), never by the way.
            var phone = PhoneNumbers.ForContact(request.PhoneNumber);
            if (profile.PhoneVerifiedAt is not null)
            {
                if (phone is not null && phone != profile.PhoneNumber) throw new BadRequestException(ErrorMessages.NumberNeedsCode);
                phone = profile.PhoneNumber;
            }
            var phoneChanged = profile.PhoneNumber != phone;

            profile.FirstName = request.FirstName.Trim();
            profile.LastName = request.LastName.Trim();
            profile.PhoneNumber = phone;
            profile.DateOfBirth = request.DateOfBirth;
            profile.Locale = request.Locale;

            // The profile in our database is the source of truth (language works without Keycloak);
            // name / locale / phone are mirrored to Keycloak on a best-effort basis.
            try
            {
                if (nameChanged)
                    await _identity.UpdateUserAsync(profile.Id, profile.FirstName, profile.LastName, cancellationToken);
                if (localeChanged || phoneChanged)
                    await _identity.SetAttributesAsync(profile.Id, new Dictionary<string, string?>
                    {
                        ["locale"] = profile.Locale,
                        ["phone_number"] = profile.PhoneNumber
                    }, cancellationToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logger.LogWarning(ex, "Keycloak profile sync failed for {UserId}; local profile saved", profile.Id);
            }

            await _service.Context.UserDevices.Where(d => d.UserId == profile.Id && d.RevokedAt == null)
                .ExecuteUpdateAsync(s => s.SetProperty(d => d.Locale, profile.Locale), cancellationToken);
            await _service.Context.SaveChangesAsync(cancellationToken);
            return true;
        }
    }
}

public class UpdateMyProfileCommandValidator : AbstractValidator<UpdateMyProfileCommand>
{
    public UpdateMyProfileCommandValidator()
    {
        RuleFor(x => x.FirstName).NotEmpty().MaximumLength(100);
        RuleFor(x => x.LastName).NotEmpty().MaximumLength(100);
        RuleFor(x => x.PhoneNumber).Matches(@"^\+?[0-9]{10,15}$").When(x => !string.IsNullOrWhiteSpace(x.PhoneNumber));
        RuleFor(x => x.Locale).Must(l => Locales.All.Contains(l)).WithMessage("Language must be en or bn.");
    }
}

public class UpdateMyLocationCommand : IRequest<bool>
{
    public double Latitude { get; set; }
    public double Longitude { get; set; }

    public class Handler : IRequestHandler<UpdateMyLocationCommand, bool>
    {
        private readonly ICoreService _service;
        public Handler(ICoreService service) => _service = service;

        public async Task<bool> Handle(UpdateMyLocationCommand request, CancellationToken cancellationToken)
        {
            var profile = await _service.GetActiveProfileAsync(cancellationToken);
            profile.Location = GeoPoints.Create(request.Latitude, request.Longitude);
            await _service.Context.SaveChangesAsync(cancellationToken);
            return true;
        }
    }
}

public class UpdateMyLocationCommandValidator : AbstractValidator<UpdateMyLocationCommand>
{
    public UpdateMyLocationCommandValidator()
    {
        RuleFor(x => x.Latitude).InclusiveBetween(-90, 90);
        RuleFor(x => x.Longitude).InclusiveBetween(-180, 180);
    }
}

public class SetAvatarCommand : IRequest<string>
{
    public Stream Content { get; set; } = Stream.Null;
    public string FileName { get; set; } = string.Empty;
    public string ContentType { get; set; } = string.Empty;

    public class Handler : IRequestHandler<SetAvatarCommand, string>
    {
        private readonly ICoreService _service;
        private readonly IPictureStorage _pictures;

        public Handler(ICoreService service, IPictureStorage pictures)
        {
            _service = service;
            _pictures = pictures;
        }

        public async Task<string> Handle(SetAvatarCommand request, CancellationToken cancellationToken)
        {
            FileRules.EnsureImage(request.ContentType, request.Content);
            var profile = await _service.GetActiveProfileAsync(cancellationToken);
            var stored = await _pictures.SaveAsync(request.Content, $"avatars/{profile.Id}", cancellationToken);
            var old = profile.AvatarUrl;
            profile.AvatarUrl = stored.Url;
            await _service.Context.SaveChangesAsync(cancellationToken);
            if (!string.IsNullOrEmpty(old)) await _pictures.DeleteAsync(old, cancellationToken);
            return stored.Url;
        }
    }
}

public static class FileRules
{
    /// <summary>High-quality product/shop photos (phone cameras produce 3–8 MB JPEGs).</summary>
    public const long MaxImageBytes = 10 * 1024 * 1024;
    private static readonly string[] ImageTypes = { "image/jpeg", "image/png", "image/webp" };

    public static void EnsureImage(string contentType, Stream content)
    {
        if (!ImageTypes.Contains(contentType, StringComparer.OrdinalIgnoreCase))
            throw new BadRequestException(PictureErrors.NotAnImage);
        if (content.CanSeek && content.Length > MaxImageBytes)
            throw new BadRequestException("The image must be 10 MB or smaller.");
        if (content.CanSeek && !HasImageSignature(content))
            throw new BadRequestException(PictureErrors.NotAnImage);
    }

    /// <summary>A scanned certificate: a picture or a PDF.</summary>
    public static void EnsureImageOrPdf(string contentType, Stream content)
    {
        if (!string.Equals(contentType, "application/pdf", StringComparison.OrdinalIgnoreCase))
        {
            EnsureImage(contentType, content);
            return;
        }
        if (content.CanSeek && content.Length > MaxImageBytes) throw new BadRequestException(ErrorMessages.FileTooLarge);
        Span<byte> head = stackalloc byte[5];
        var read = content.ReadAtLeast(head, 5, throwOnEndOfStream: false);
        content.Position = 0;
        if (read < 5 || !head.SequenceEqual("%PDF-"u8)) throw new BadRequestException(ErrorMessages.NotImageOrPdf);
    }

    /// <summary>What a scanned paper never needs: a program, a command for the computer or another file inside the PDF.</summary>
    private static readonly byte[][] ActiveParts = ["/JavaScript"u8.ToArray(), "/Launch"u8.ToArray(), "/EmbeddedFile"u8.ToArray()];

    /// <summary>
    /// BR-126: a PDF is kept as it came, so it is looked at first: nothing that runs, and no virus. While a scanner that is set does
    /// not answer, no PDF is taken; a photo of the paper always works.
    /// </summary>
    public static async Task EnsureSafePdfAsync(Stream content, IFileScanner scanner, CancellationToken cancellationToken)
    {
        using var copy = new MemoryStream();
        await content.CopyToAsync(copy, cancellationToken);
        content.Position = 0;
        if (ActiveParts.Any(part => copy.GetBuffer().AsSpan(0, (int)copy.Length).IndexOf(part) >= 0)) throw new BadRequestException(ErrorMessages.PdfWithProgram);
        var scan = await scanner.ScanAsync(content, cancellationToken);
        if (scan.State == FileScanState.Infected) throw new BadRequestException(ErrorMessages.FileWithVirus);
        if (scan.State == FileScanState.NotAvailable) throw new ServiceUnavailableException(ErrorMessages.FileCheckDown);
    }

    /// <summary>Checks the file's magic bytes (the declared content type comes from the client).</summary>
    public static bool HasImageSignature(Stream content)
    {
        var position = content.Position;
        Span<byte> head = stackalloc byte[12];
        var read = 0;
        while (read < head.Length)
        {
            var n = content.Read(head[read..]);
            if (n == 0) break;
            read += n;
        }
        content.Position = position;
        if (read < 12) return false;

        var jpeg = head[0] == 0xFF && head[1] == 0xD8 && head[2] == 0xFF;
        var png = head[..8].SequenceEqual(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A });
        var webp = head[..4].SequenceEqual("RIFF"u8) && head[8..12].SequenceEqual("WEBP"u8);
        return jpeg || png || webp;
    }
}

/// <summary>Customer/farmer/rider closes the account (C16): status deactivated, Keycloak disabled, devices revoked.</summary>
public class DeactivateMyAccountCommand : IRequest<bool>
{
    public string? Reason { get; set; }

    public class Handler : IRequestHandler<DeactivateMyAccountCommand, bool>
    {
        private readonly ICoreService _service;
        private readonly IIdentityProvider _identity;

        public Handler(ICoreService service, IIdentityProvider identity)
        {
            _service = service;
            _identity = identity;
        }

        public async Task<bool> Handle(DeactivateMyAccountCommand request, CancellationToken cancellationToken)
        {
            var profile = await _service.GetActiveProfileAsync(cancellationToken);
            var activeOrders = await _service.Context.Orders.AnyAsync(o => o.CustomerId == profile.Id
                && (o.Status == OrderStatus.Placed || o.Status == OrderStatus.RiderAssigned || o.Status == OrderStatus.OnDelivery), cancellationToken);
            var activeDelivery = await _service.Context.Deliveries.AnyAsync(d => d.Rider!.UserId == profile.Id
                && (d.Status == DeliveryStatus.Assigned || d.Status == DeliveryStatus.PickedUp), cancellationToken);
            var shopWork = await _service.Context.ShopOrders.AnyAsync(s => s.Shop!.OwnerUserId == profile.Id
                && s.Status != ShopOrderStatus.Delivered && s.Status != ShopOrderStatus.Cancelled, cancellationToken);
            // BR-110: goods on their way back wait for this rider or this shop.
            var goodsOnTheWay = await _service.Context.GoodsReturns.AnyAsync(g => (g.Rider!.UserId == profile.Id || g.Shop!.OwnerUserId == profile.Id)
                && Services.ReturnedGoods.OpenStatuses.Contains(g.Status), cancellationToken);
            if (activeOrders || activeDelivery || shopWork || goodsOnTheWay)
                throw new BadRequestException("Finish your active orders and deliveries before closing the account.");
            // BR-114: requested money has left the balance already, but a "no" would bring it back to a closed account.
            if (await _service.Context.WithdrawalRequests.AnyAsync(w => w.Wallet!.OwnerUserId == profile.Id && (w.Status == WithdrawalStatus.Pending || w.Status == WithdrawalStatus.Approved), cancellationToken))
                throw new BadRequestException(ErrorMessages.PayoutStillOpen);
            var balance = await _service.Context.Wallets.Where(w => w.OwnerUserId == profile.Id)
                .SumAsync(w => (decimal?)(w.Balance + w.CashInHand), cancellationToken) ?? 0;
            if (balance > 0)
                throw new BadRequestException("Withdraw your balance and settle cash in hand before closing the account.");

            profile.Status = UserStatus.Deactivated;
            profile.PhoneVerifiedAt = null; // the number is free again, for a new account of the same person
            await _service.Context.Shops.Where(s => s.OwnerUserId == profile.Id)
                .ExecuteUpdateAsync(s => s.SetProperty(x => x.Status, ShopStatus.Closed), cancellationToken);
            await _service.Context.RiderProfiles.Where(r => r.UserId == profile.Id)
                .ExecuteUpdateAsync(s => s.SetProperty(x => x.IsOnShift, false), cancellationToken);
            var now = DateTimeOffset.UtcNow;
            await _service.Context.UserDevices.Where(d => d.UserId == profile.Id && d.RevokedAt == null)
                .ExecuteUpdateAsync(s => s.SetProperty(d => d.RevokedAt, now).SetProperty(d => d.PushToken, (string?)null), cancellationToken);
            await _service.Context.SaveChangesAsync(cancellationToken);
            await _identity.SetEnabledAsync(profile.Id, false, cancellationToken);
            return true;
        }
    }
}

// ------------------------------------------------------------------ addresses

public class GetMyAddressesQuery : IRequest<IReadOnlyList<UserAddressModel>>
{
    public class Handler : IRequestHandler<GetMyAddressesQuery, IReadOnlyList<UserAddressModel>>
    {
        private readonly ICoreService _service;
        private readonly Shared.Contracts.IMapper<UserAddress, UserAddressModel> _mapper;

        public Handler(ICoreService service, Shared.Contracts.IMapper<UserAddress, UserAddressModel> mapper)
        {
            _service = service;
            _mapper = mapper;
        }

        public async Task<IReadOnlyList<UserAddressModel>> Handle(GetMyAddressesQuery request, CancellationToken cancellationToken)
        {
            var list = await _service.Context.UserAddresses.AsNoTracking()
                .Where(a => a.UserId == _service.CurrentUserId)
                .OrderByDescending(a => a.IsDefault).ThenByDescending(a => a.CreatedDateTime)
                .ToListAsync(cancellationToken);
            return _mapper.MapList(list).ToList();
        }
    }
}

public class UpsertMyAddressCommand : IRequest<Guid>
{
    public Guid? Id { get; set; }
    public AddressLabel Label { get; set; } = AddressLabel.Home;
    public string RecipientName { get; set; } = string.Empty;
    public string PhoneNumber { get; set; } = string.Empty;
    public AddressModel Address { get; set; } = new();
    public double Latitude { get; set; }
    public double Longitude { get; set; }
    public bool IsDefault { get; set; }

    public class Handler : IRequestHandler<UpsertMyAddressCommand, Guid>
    {
        private readonly ICoreService _service;
        public Handler(ICoreService service) => _service = service;

        public async Task<Guid> Handle(UpsertMyAddressCommand request, CancellationToken cancellationToken)
        {
            var userId = _service.CurrentUserId;
            UserAddress entity;
            if (request.Id is { } id)
            {
                entity = await _service.Context.UserAddresses.FirstOrDefaultAsync(a => a.Id == id && a.UserId == userId, cancellationToken)
                         ?? throw new NotFoundException(ErrorMessages.AddressNotFound);
            }
            else
            {
                entity = new UserAddress { Id = Guid.NewGuid(), UserId = userId };
                _service.Context.UserAddresses.Add(entity);
            }

            var hasAny = await _service.Context.UserAddresses.AnyAsync(a => a.UserId == userId && a.Id != entity.Id, cancellationToken);
            entity.Label = request.Label;
            entity.RecipientName = request.RecipientName.Trim();
            entity.PhoneNumber = request.PhoneNumber.Trim();
            entity.Address = request.Address.ToEntity();
            entity.Location = GeoPoints.Create(request.Latitude, request.Longitude);
            entity.IsDefault = request.IsDefault || !hasAny;

            if (entity.IsDefault)
                await _service.Context.UserAddresses.Where(a => a.UserId == userId && a.Id != entity.Id && a.IsDefault)
                    .ExecuteUpdateAsync(s => s.SetProperty(a => a.IsDefault, false), cancellationToken);

            await _service.Context.SaveChangesAsync(cancellationToken);
            return entity.Id;
        }
    }
}

public class UpsertMyAddressCommandValidator : AbstractValidator<UpsertMyAddressCommand>
{
    public UpsertMyAddressCommandValidator()
    {
        RuleFor(x => x.RecipientName).NotEmpty().MaximumLength(150);
        RuleFor(x => x.PhoneNumber).NotEmpty().Matches(@"^\+?[0-9]{10,15}$");
        RuleFor(x => x.Address).SetValidator(new AddressModelValidator());
        RuleFor(x => x.Latitude).InclusiveBetween(-90, 90);
        RuleFor(x => x.Longitude).InclusiveBetween(-180, 180);
    }
}

public class DeleteMyAddressCommand : IRequest<bool>
{
    public Guid Id { get; set; }

    public class Handler : IRequestHandler<DeleteMyAddressCommand, bool>
    {
        private readonly ICoreService _service;
        public Handler(ICoreService service) => _service = service;

        public async Task<bool> Handle(DeleteMyAddressCommand request, CancellationToken cancellationToken)
        {
            var entity = await _service.Context.UserAddresses.FirstOrDefaultAsync(a => a.Id == request.Id && a.UserId == _service.CurrentUserId, cancellationToken)
                         ?? throw new NotFoundException(ErrorMessages.AddressNotFound);
            _service.Context.UserAddresses.Remove(entity); // soft delete via DbContext
            await _service.Context.SaveChangesAsync(cancellationToken);
            return true;
        }
    }
}

// ------------------------------------------------------------------ devices (push registration)

/// <summary>Registers / refreshes this app installation for push (CodePack Studio device model).</summary>
public class RegisterDeviceCommand : IRequest<bool>
{
    /// <summary>Client-generated id, stable per installation.</summary>
    public Guid DeviceId { get; set; }
    public AppType AppType { get; set; }
    public string Platform { get; set; } = DevicePlatforms.Android;
    public string? DeviceName { get; set; }
    public string? OsVersion { get; set; }
    public string AppVersion { get; set; } = "1.0.0";
    public string PushProvider { get; set; } = PushProviders.Fcm;
    public string? PushToken { get; set; }

    public class Handler : IRequestHandler<RegisterDeviceCommand, bool>
    {
        private readonly ICoreService _service;
        public Handler(ICoreService service) => _service = service;

        public async Task<bool> Handle(RegisterDeviceCommand request, CancellationToken cancellationToken)
        {
            var profile = await _service.GetActiveProfileAsync(cancellationToken);
            var now = DateTimeOffset.UtcNow;

            // A push token belongs to one installation: drop it from any other row (account switch on the same phone).
            if (!string.IsNullOrWhiteSpace(request.PushToken))
                await _service.Context.UserDevices.Where(d => d.PushToken == request.PushToken && d.Id != request.DeviceId)
                    .ExecuteUpdateAsync(s => s.SetProperty(d => d.PushToken, (string?)null)
                        .SetProperty(d => d.PushProvider, PushProviders.None), cancellationToken);

            var device = await _service.Context.UserDevices.FirstOrDefaultAsync(d => d.Id == request.DeviceId, cancellationToken);
            if (device is null)
            {
                device = new UserDevice { Id = request.DeviceId };
                _service.Context.UserDevices.Add(device);
            }

            device.UserId = profile.Id;
            device.AppType = request.AppType;
            device.Platform = request.Platform;
            device.DeviceName = request.DeviceName;
            device.OsVersion = request.OsVersion;
            device.AppVersion = request.AppVersion;
            device.PushToken = request.PushToken;
            device.PushProvider = string.IsNullOrWhiteSpace(request.PushToken) ? PushProviders.None : request.PushProvider;
            device.Locale = profile.Locale;
            device.LastSeenAt = now;
            device.RevokedAt = null;

            await _service.Context.SaveChangesAsync(cancellationToken);
            return true;
        }
    }
}

public class RegisterDeviceCommandValidator : AbstractValidator<RegisterDeviceCommand>
{
    public RegisterDeviceCommandValidator()
    {
        RuleFor(x => x.DeviceId).NotEmpty();
        RuleFor(x => x.AppType).IsInEnum();
        RuleFor(x => x.Platform).Must(p => DevicePlatforms.All.Contains(p)).WithMessage("Platform must be android, ios or web.");
        RuleFor(x => x.PushProvider).Must(p => PushProviders.All.Contains(p));
        RuleFor(x => x.AppVersion).NotEmpty().MaximumLength(50);
        RuleFor(x => x.PushToken).MaximumLength(4096);
    }
}

public class UnregisterDeviceCommand : IRequest<bool>
{
    public Guid DeviceId { get; set; }

    public class Handler : IRequestHandler<UnregisterDeviceCommand, bool>
    {
        private readonly ICoreService _service;
        public Handler(ICoreService service) => _service = service;

        public async Task<bool> Handle(UnregisterDeviceCommand request, CancellationToken cancellationToken)
        {
            var device = await _service.Context.UserDevices.FirstOrDefaultAsync(d => d.Id == request.DeviceId && d.UserId == _service.CurrentUserId, cancellationToken);
            if (device is null) return true;
            device.Revoke(DateTimeOffset.UtcNow);
            await _service.Context.SaveChangesAsync(cancellationToken);
            return true;
        }
    }
}
