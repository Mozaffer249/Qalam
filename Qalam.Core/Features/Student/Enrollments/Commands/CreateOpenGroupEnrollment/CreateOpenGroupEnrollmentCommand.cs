using MediatR;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Qalam.Core.Bases;
using Qalam.Core.Contracts;
using Qalam.Data.DTOs.Course;

namespace Qalam.Core.Features.Student.Enrollments.Commands.CreateOpenGroupEnrollment;

/// <summary>
/// Direct enrollment into an Open Group course. No slot selection (the cohort schedule is fixed),
/// no invitations. One student per enrollment; each student pays independently.
/// </summary>
public class CreateOpenGroupEnrollmentCommand
    : IRequest<Response<CreateIndividualEnrollmentResultDto>>, IAuthenticatedRequest
{
    [BindNever]
    public int UserId { get; set; }

    /// <summary>Route-bound course id.</summary>
    [BindNever]
    public int CourseId { get; set; }

    public CreateOpenGroupEnrollmentDto Data { get; set; } = new();
}

public class CreateOpenGroupEnrollmentDto
{
    /// <summary>
    /// The learner to enroll. Empty → self (adult student). Exactly one id when a guardian enrolls a child.
    /// </summary>
    public List<int>? StudentIds { get; set; }
}
