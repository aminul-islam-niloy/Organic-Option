using FluentValidation;
using OrganicOption.Domain.Enums;

namespace OrganicOption.Application.ApplicationLogic.AdminLogic;

// A value left out of the body arrives as 0, which is no value of these enums: refuse it here instead of failing in the database.

public class SetUserStatusCommandValidator : AbstractValidator<SetUserStatusCommand>
{
    public SetUserStatusCommandValidator()
    {
        RuleFor(x => x.UserId).NotEmpty();
        RuleFor(x => x.Status).IsInEnum();
    }
}

public class SetUserRoleCommandValidator : AbstractValidator<SetUserRoleCommand>
{
    public SetUserRoleCommandValidator()
    {
        RuleFor(x => x.UserId).NotEmpty();
        RuleFor(x => x.AppType).IsInEnum();
    }
}

public class ReviewVerificationCommandValidator : AbstractValidator<ReviewVerificationCommand>
{
    public ReviewVerificationCommandValidator()
    {
        RuleFor(x => x.ProfileId).NotEmpty();
        RuleFor(x => x.Decision).IsInEnum();
    }
}

public class AdjustWalletCommandValidator : AbstractValidator<AdjustWalletCommand>
{
    public AdjustWalletCommandValidator() => RuleFor(x => x.OwnerType).IsInEnum();
}
