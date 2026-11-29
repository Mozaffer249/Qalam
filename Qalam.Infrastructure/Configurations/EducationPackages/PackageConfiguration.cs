using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Qalam.Data.Entity.Packages;

namespace Qalam.Infrastructure.Configurations.Packages;

public sealed class EducationPackageConfiguration : IEntityTypeConfiguration<EducationPackage>
{
    public void Configure(EntityTypeBuilder<EducationPackage> builder)
    {
        builder.ToTable("EducationPackages", "course");
        builder.Property(x => x.Revision).IsConcurrencyToken();
        builder.Property(x => x.NameAr).HasMaxLength(100);
        builder.Property(x => x.NameEn).HasMaxLength(100);
        builder.Property(x => x.DescriptionAr).HasMaxLength(1000);
        builder.Property(x => x.DescriptionEn).HasMaxLength(1000);
        builder.Property(x => x.OriginalPrice).HasPrecision(18, 2);
        builder.Property(x => x.DiscountPercent).HasPrecision(5, 2);
        builder.HasIndex(x => new { x.IsDeleted, x.IsActive, x.SaleEndsAt });
    }
}

public sealed class EducationPackageItemConfiguration : IEntityTypeConfiguration<EducationPackageItem>
{
    public void Configure(EntityTypeBuilder<EducationPackageItem> builder)
    {
        builder.ToTable("EducationPackageItems", "course");
        builder.HasKey(x => new { x.EducationPackageId, x.SubjectId });
        builder.HasIndex(x => new { x.EducationPackageId, x.CourseId }).IsUnique();
        builder.HasOne(x => x.Package).WithMany(x => x.Items).HasForeignKey(x => x.EducationPackageId);
        builder.HasOne(x => x.Subject).WithMany().OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.Course).WithMany().OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class PackageSubscriptionConfiguration : IEntityTypeConfiguration<PackageSubscription>
{
    public void Configure(EntityTypeBuilder<PackageSubscription> builder)
    {
        builder.ToTable("PackageSubscriptions", "course");
        builder.Property(x => x.RequestHash).HasMaxLength(64);
        builder.HasIndex(x => new { x.PayerUserId, x.CheckoutKey }).IsUnique();
        builder.HasIndex(x => new { x.EducationPackageId, x.Status });
        builder.HasIndex(x => new { x.Status, x.PaymentDeadline });
        builder.HasOne(x => x.Package).WithMany().HasForeignKey(x => x.EducationPackageId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.Payer).WithMany().HasForeignKey(x => x.PayerUserId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.PrimaryStudent).WithMany().OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.ActivatedPayment).WithMany().OnDelete(DeleteBehavior.Restrict);
        builder.HasMany(x => x.Enrollments).WithOne(x => x.PackageSubscription).OnDelete(DeleteBehavior.Restrict);
    }
}
