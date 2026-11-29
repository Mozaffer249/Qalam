using Qalam.Data.Entity.Common.Enums;
using Qalam.Data.Entity.Packages;

namespace Qalam.Data.DTOs.Packages;

public sealed record PackagePriceDto(decimal OriginalPrice, decimal DiscountPercent, decimal DiscountAmount, decimal FinalPrice, string Currency = "SAR");

public sealed record PackageSessionDto(int Number, int DurationMinutes);

public sealed record PackageCourseDto(int SubjectId, string SubjectNameAr, string SubjectNameEn,
    string DomainCode, string DomainNameAr, string DomainNameEn, int CourseId, string CourseTitle,
    int TeacherId, bool IsGroup, int? MaxStudents, int SessionsCount, bool IsEligible,
    IReadOnlyList<PackageSessionDto> Sessions);

public sealed record PackageDto(int Id, int Revision, string NameAr, string NameEn, string? DescriptionAr,
    string? DescriptionEn, PackagePriceDto Price, DateTime SaleStartsAt, DateTime SaleEndsAt, int StudyDays,
    bool AllowsGroup, bool IsActive, bool IsAvailable, IReadOnlyList<PackageCourseDto> Courses);

public sealed record PackageItemInput(int SubjectId, int CourseId);

public sealed class SavePackageDto
{
    public int Revision { get; set; }
    public string NameAr { get; set; } = "";
    public string NameEn { get; set; } = "";
    public string? DescriptionAr { get; set; }
    public string? DescriptionEn { get; set; }
    public decimal OriginalPrice { get; set; }
    public decimal DiscountPercent { get; set; }
    public DateTimeOffset SaleStartsAt { get; set; }
    public DateTimeOffset SaleEndsAt { get; set; }
    public int StudyDays { get; set; }
    public bool AllowsGroup { get; set; }
    public List<PackageItemInput> Courses { get; set; } = [];
}

public sealed record PackageStatusInput(int Revision, bool IsActive);
public sealed record PackageSlotInput(int SessionNumber, int TeacherAvailabilityId, DateOnly Date);
public sealed record PackageBookingInput(int CourseId, List<PackageSlotInput> Slots);

public sealed class CreatePackageSubscriptionDto
{
    public int PackageId { get; set; }
    public int PackageRevision { get; set; }
    public Guid CheckoutKey { get; set; }
    public int? PrimaryStudentId { get; set; }
    public List<int> GroupStudentIds { get; set; } = [];
    public List<PackageBookingInput> Bookings { get; set; } = [];
}

public sealed record PackageEnrollmentDto(int EnrollmentId, int CourseId, decimal Amount, EnrollmentStatus Status);
public sealed record PackageSubscriptionDto(int Id, PackageDto Package, int PrimaryStudentId, PackageSubscriptionStatus Status,
    DateTime PaymentDeadline, DateTime? ActivatedAt, DateTime? StudyEndsAt, int? PaymentId,
    IReadOnlyList<PackageEnrollmentDto> Enrollments);

public sealed class PackagePaymentInput
{
    public string Method { get; set; } = "";
    public string? AppReturnUrl { get; set; }
}

public sealed record PackageCheckoutResultDto(
    Payment.PaymentIntentDto? Intent = null, Payment.PaymentResultDto? Payment = null);
