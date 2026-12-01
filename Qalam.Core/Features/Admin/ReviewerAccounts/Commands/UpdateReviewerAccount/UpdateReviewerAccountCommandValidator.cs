using FluentValidation;

namespace Qalam.Core.Features.Admin.ReviewerAccounts.Commands.UpdateReviewerAccount;

public class UpdateReviewerAccountCommandValidator : AbstractValidator<UpdateReviewerAccountCommand>
{
    public UpdateReviewerAccountCommandValidator()
    {
        RuleFor(x => x.Data).NotNull();
        RuleFor(x => x.Data.Notes).MaximumLength(500).When(x => x.Data.Notes != null);
    }
}
