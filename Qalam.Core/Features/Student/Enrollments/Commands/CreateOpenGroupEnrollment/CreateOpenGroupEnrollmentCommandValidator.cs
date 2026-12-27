using FluentValidation;

namespace Qalam.Core.Features.Student.Enrollments.Commands.CreateOpenGroupEnrollment;

public class CreateOpenGroupEnrollmentCommandValidator : AbstractValidator<CreateOpenGroupEnrollmentCommand>
{
    public CreateOpenGroupEnrollmentCommandValidator()
    {
        RuleFor(x => x.CourseId).GreaterThan(0);
        RuleFor(x => x.Data).NotNull();
        When(x => x.Data?.StudentIds != null, () =>
        {
            RuleFor(x => x.Data.StudentIds!)
                .Must(ids => ids.Count(id => id > 0) <= 1)
                .WithMessage("Open group enrollment accepts at most one student.");
        });
    }
}
