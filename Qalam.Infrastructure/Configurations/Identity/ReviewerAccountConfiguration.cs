using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Qalam.Data.Entity.Identity;

namespace Qalam.Infrastructure.Configurations.Identity;

public class ReviewerAccountConfiguration : IEntityTypeConfiguration<ReviewerAccount>
{
    public void Configure(EntityTypeBuilder<ReviewerAccount> builder)
    {
        builder.ToTable("ReviewerAccounts", "identity");

        builder.HasKey(e => e.Id);
        builder.HasIndex(e => e.UserId).IsUnique();
        builder.HasIndex(e => e.IsActive);

        builder.Property(e => e.Notes).HasMaxLength(500);

        builder.HasOne(e => e.User)
            .WithOne()
            .HasForeignKey<ReviewerAccount>(e => e.UserId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(e => e.CreatedByUser)
            .WithMany()
            .HasForeignKey(e => e.CreatedByUserId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
