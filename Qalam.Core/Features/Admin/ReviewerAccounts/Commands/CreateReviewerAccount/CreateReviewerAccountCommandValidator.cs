using FluentValidation;

namespace Qalam.Core.Features.Admin.ReviewerAccounts.Commands.CreateReviewerAccount;

public class CreateReviewerAccountCommandValidator : AbstractValidator<CreateReviewerAccountCommand>
{
    public CreateReviewerAccountCommandValidator()
    {
        RuleFor(x => x.Data).NotNull();
        RuleFor(x => x.Data.PhoneCountryCode)
            .NotEmpty()
            .MaximumLength(5)
            .Matches(@"^\+\d{1,4}$")
            .WithMessage("Phone country code must start with '+' and contain 1-4 digits.");
        RuleFor(x => x.Data.PhoneNumber)
            .NotEmpty()
            .MaximumLength(20)
            .Matches(@"^\d+$")
            .WithMessage("Phone number must contain only digits.");
        RuleFor(x => x.Data.Email)
            .NotEmpty()
            .EmailAddress()
            .MaximumLength(256);
        RuleFor(x => x.Data.FirstName).NotEmpty().MaximumLength(100);
        RuleFor(x => x.Data.LastName).NotEmpty().MaximumLength(100);
        RuleFor(x => x.Data.DomainId).GreaterThan(0);
        RuleFor(x => x.Data.Notes).MaximumLength(500).When(x => x.Data.Notes != null);
    }
}
