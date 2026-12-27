using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Qalam.Data.Entity.Course;

namespace Qalam.Infrastructure.Configurations.Course;

public class CourseGroupSessionConfiguration : IEntityTypeConfiguration<CourseGroupSession>
{
    public void Configure(EntityTypeBuilder<CourseGroupSession> builder)
    {
        builder.ToTable("CourseGroupSessions", "course");

        builder.HasKey(e => e.Id);

        builder.HasIndex(e => e.CourseId);
        builder.HasIndex(e => e.Date);
        builder.HasIndex(e => e.Status);

        builder.Property(e => e.Date).HasColumnType("date");
        builder.Property(e => e.DurationMinutes).IsRequired();
        builder.Property(e => e.TeacherNote).HasMaxLength(2000);

        builder.HasOne(e => e.Course)
               .WithMany(c => c.GroupSessions)
               .HasForeignKey(e => e.CourseId)
               .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(e => e.CourseSession)
               .WithMany()
               .HasForeignKey(e => e.CourseSessionId)
               .OnDelete(DeleteBehavior.SetNull);

        builder.HasOne(e => e.TeachingMode)
               .WithMany()
               .HasForeignKey(e => e.TeachingModeId)
               .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(e => e.Location)
               .WithMany()
               .HasForeignKey(e => e.LocationId)
               .OnDelete(DeleteBehavior.Restrict);
    }
}
