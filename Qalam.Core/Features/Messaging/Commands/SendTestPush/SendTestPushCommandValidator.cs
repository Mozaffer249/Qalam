using FluentValidation;

namespace Qalam.Core.Features.Messaging.Commands.SendTestPush;

public class SendTestPushCommandValidator : AbstractValidator<SendTestPushCommand>
{
    public SendTestPushCommandValidator()
    {
        RuleFor(x => x.DeviceToken)
            .NotEmpty().WithMessage("Device token is required");

        RuleFor(x => x.Title)
            .NotEmpty().MaximumLength(100);

        RuleFor(x => x.Body)
            .NotEmpty().MaximumLength(500);
    }
}
