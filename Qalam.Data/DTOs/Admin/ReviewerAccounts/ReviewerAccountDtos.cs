using System;
using Qalam.Data.Entity.Common.Enums;

namespace Qalam.Data.DTOs.Admin.ReviewerAccounts;

public class ReviewerAccountAdminDto
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public string? PhoneNumber { get; set; }
    public string? Email { get; set; }
    public string? FullName { get; set; }
    public bool IsActive { get; set; }
    public string? Notes { get; set; }
    public int? DomainId { get; set; }
    public int? CurriculumId { get; set; }
    public int? LevelId { get; set; }
    public int? GradeId { get; set; }
    public int CreatedByUserId { get; set; }
    public string? CreatedByName { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? UpdatedAt { get; set; }
}

public class CreateReviewerAccountDto
{
    public string PhoneCountryCode { get; set; } = "+966";
    public string PhoneNumber { get; set; } = null!;
    public string Email { get; set; } = null!;
    public string FirstName { get; set; } = null!;
    public string LastName { get; set; } = null!;
    public int DomainId { get; set; }
    public int? CurriculumId { get; set; }
    public int? LevelId { get; set; }
    public int? GradeId { get; set; }
    public Gender? Gender { get; set; }
    public DateOnly? DateOfBirth { get; set; }
    public string? Notes { get; set; }
}

public class UpdateReviewerAccountDto
{
    public string? Notes { get; set; }
}

public class SetReviewerAccountActiveDto
{
    public bool IsActive { get; set; }
}
