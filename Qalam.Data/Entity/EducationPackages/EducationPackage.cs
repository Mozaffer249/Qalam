using Qalam.Data.Commons;
using Qalam.Data.Entity.Education;
using Qalam.Data.Entity.Identity;

namespace Qalam.Data.Entity.Packages;

public sealed class EducationPackage : AuditableEntity
{
    public int Id { get; set; }
    public int Revision { get; set; } = 1;
    public string NameAr { get; set; } = "";
    public string NameEn { get; set; } = "";
    public string? DescriptionAr { get; set; }
    public string? DescriptionEn { get; set; }
    public decimal OriginalPrice { get; set; }
    public decimal DiscountPercent { get; set; }
    public DateTime SaleStartsAt { get; set; }
    public DateTime SaleEndsAt { get; set; }
    public int StudyDays { get; set; }
    public bool AllowsGroup { get; set; }
    public bool IsActive { get; set; }
    public bool IsDeleted { get; set; }
    public ICollection<EducationPackageItem> Items { get; set; } = [];
}

public sealed class EducationPackageItem
{
    public int EducationPackageId { get; set; }
    public EducationPackage Package { get; set; } = null!;
    public int SubjectId { get; set; }
    public Subject Subject { get; set; } = null!;
    public int CourseId { get; set; }
    public Course.Course Course { get; set; } = null!;
}

public enum PackageSubscriptionStatus
{
    PendingPayment = 1,
    Active = 2,
    Completed = 3,
    Cancelled = 4,
    Expired = 5
}

public sealed class PackageSubscription : AuditableEntity
{
    public int Id { get; set; }
    public int EducationPackageId { get; set; }
    public EducationPackage Package { get; set; } = null!;
    public int PayerUserId { get; set; }
    public User Payer { get; set; } = null!;
    public int PrimaryStudentId { get; set; }
    public Student.Student PrimaryStudent { get; set; } = null!;
    public Guid CheckoutKey { get; set; }
    public string RequestHash { get; set; } = "";
    public string OfferSnapshot { get; set; } = "";
    public PackageSubscriptionStatus Status { get; set; }
    public DateTime PaymentDeadline { get; set; }
    public DateTime? ActivatedAt { get; set; }
    public DateTime? StudyEndsAt { get; set; }
    public int? ActivatedPaymentId { get; set; }
    public Payment.Payment? ActivatedPayment { get; set; }
    public ICollection<Course.Enrollment> Enrollments { get; set; } = [];
}
