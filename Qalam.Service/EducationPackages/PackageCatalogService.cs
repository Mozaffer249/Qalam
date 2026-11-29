using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Qalam.Data.DTOs.Packages;
using Qalam.Data.Entity.Common.Enums;
using Qalam.Data.Entity.Course;
using Qalam.Data.Entity.Education;
using Qalam.Data.Entity.Packages;
using Qalam.Infrastructure.context;
using Qalam.Infrastructure.Repositories;
using Qalam.Service.Abstracts;

namespace Qalam.Service.Packages;

public sealed class PackageCatalogService(ApplicationDBContext db, IAuditService audit)
{
    internal IQueryable<Course> Courses => db.Courses
        .Include(x => x.TeacherSubject).ThenInclude(x => x.Subject).ThenInclude(x => x.Domain)
        .Include(x => x.SessionType).Include(x => x.Sessions);

    internal IQueryable<EducationPackage> Offers => db.EducationPackages.Where(x => !x.IsDeleted)
        .Include(x => x.Items).ThenInclude(x => x.Subject).ThenInclude(x => x.Domain)
        .Include(x => x.Items).ThenInclude(x => x.Course).ThenInclude(x => x.TeacherSubject)
            .ThenInclude(x => x.Subject).ThenInclude(x => x.Domain)
        .Include(x => x.Items).ThenInclude(x => x.Course).ThenInclude(x => x.SessionType)
        .Include(x => x.Items).ThenInclude(x => x.Course).ThenInclude(x => x.Sessions);

    public async Task<List<PackageDto>> ListAsync(bool admin, int? courseId, int? subjectId, string? domainCode, CancellationToken ct)
    {
        domainCode = string.IsNullOrWhiteSpace(domainCode) ? null : domainCode.Trim();
        var now = DateTime.UtcNow;
        var query = Offers.AsNoTracking();
        if (!admin)
            query = query.Where(x => x.IsActive && x.SaleStartsAt <= now && now < x.SaleEndsAt);
        if (courseId.HasValue || subjectId.HasValue || !string.IsNullOrWhiteSpace(domainCode))
            query = query.Where(x => x.Items.Any(i => (!courseId.HasValue || i.CourseId == courseId)
                && (!subjectId.HasValue || i.SubjectId == subjectId)
                && (domainCode == null || i.Subject.Domain.Code == domainCode)));

        return (await query.OrderByDescending(x => x.Id).ToListAsync(ct))
            .Select(x => Describe(x, now)).Where(x => admin || x.IsAvailable).ToList();
    }

    public async Task<PackageDto> GetAsync(int id, bool admin, CancellationToken ct)
    {
        var entity = await Offers.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, ct)
            ?? throw new PackageException("PackageNotFound");
        var result = Describe(entity, DateTime.UtcNow);
        return admin || result.IsAvailable ? result : throw new PackageException("PackageNotFound");
    }

    public async Task<List<PackageCourseDto>> EligibleCoursesAsync(string? search, int? subjectId, string? domainCode, CancellationToken ct)
    {
        var query = Courses.AsNoTracking().Where(c => c.IsActive && c.Status == CourseStatus.Published
            && c.CanIncludeInPackages && !c.IsFlexible && c.TeacherSubject.IsActive
            && c.TeacherSubject.Subject.IsActive && c.TeacherSubject.Subject.Domain.IsActive
            && c.Sessions.Any());
        if (subjectId.HasValue)
            query = query.Where(c => c.TeacherSubject.SubjectId == subjectId);
        if (!string.IsNullOrWhiteSpace(domainCode))
            query = query.Where(c => c.TeacherSubject.Subject.Domain.Code == domainCode);
        if (!string.IsNullOrWhiteSpace(search))
        {
            search = search.Trim();
            query = query.Where(c => c.Title.Contains(search) || c.TeacherSubject.Subject.NameAr.Contains(search)
                || c.TeacherSubject.Subject.NameEn.Contains(search));
        }
        return (await query.OrderBy(c => c.Title).ThenBy(c => c.Id).Take(100).ToListAsync(ct))
            .Where(c => IsEligible(c, c.SubjectId, true)).Select(c => DescribeCourse(c, c.TeacherSubject.Subject, true)).ToList();
    }

    public async Task<PackageDto> SaveAsync(int? id, SavePackageDto input, int userId, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var package = id.HasValue
            ? await FindForChangeAsync(id.Value, input.Revision, ct)
            : new EducationPackage { CreatedBy = userId };
        var before = id.HasValue ? Describe(package, DateTime.UtcNow) : null;

        var courseIds = input.Courses.Select(x => x.CourseId).ToArray();
        var courses = await Courses.Where(x => courseIds.Contains(x.Id)).ToDictionaryAsync(x => x.Id, ct);
        if (input.Courses.Any(x => !courses.TryGetValue(x.CourseId, out var course)
                || !IsEligible(course, x.SubjectId, input.AllowsGroup)))
            throw new PackageException("PackageCourseIneligible");

        var requestedSubjects = input.Courses.Select(x => x.SubjectId).ToHashSet();
        db.EducationPackageItems.RemoveRange(package.Items.Where(x => !requestedSubjects.Contains(x.SubjectId)).ToArray());
        foreach (var item in input.Courses)
        {
            var existing = package.Items.SingleOrDefault(x => x.SubjectId == item.SubjectId);
            if (existing == null)
                package.Items.Add(new()
                {
                    Subject = courses[item.CourseId].TeacherSubject.Subject,
                    Course = courses[item.CourseId]
                });
            else
                existing.Course = courses[item.CourseId];
        }

        package.NameAr = input.NameAr.Trim();
        package.NameEn = input.NameEn.Trim();
        package.DescriptionAr = input.DescriptionAr?.Trim();
        package.DescriptionEn = input.DescriptionEn?.Trim();
        package.OriginalPrice = input.OriginalPrice;
        package.DiscountPercent = input.DiscountPercent;
        package.SaleStartsAt = input.SaleStartsAt.UtcDateTime;
        package.SaleEndsAt = input.SaleEndsAt.UtcDateTime;
        package.StudyDays = input.StudyDays;
        package.AllowsGroup = input.AllowsGroup;
        if (id.HasValue)
            Touch(package, userId);
        else
            db.EducationPackages.Add(package);

        await SaveChangesAsync(ct);
        var after = Describe(package, DateTime.UtcNow);
        await WriteAuditAsync(id.HasValue ? "PackageUpdated" : "PackageCreated", package.Id, userId, before, after);
        await transaction.CommitAsync(ct);
        return after;
    }

    public async Task<PackageDto> ChangeStatusAsync(int id, int revision, bool active, bool delete, int userId, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var package = await FindForChangeAsync(id, revision, ct);
        var before = Describe(package, DateTime.UtcNow);
        if (active && (package.SaleEndsAt <= DateTime.UtcNow || !package.Items.Any()
            || package.Items.Any(x => !IsEligible(x.Course, x.SubjectId, package.AllowsGroup))))
            throw new PackageException("PackageUnavailable");

        package.IsActive = active;
        package.IsDeleted = delete;
        if (delete)
            db.EducationPackageItems.RemoveRange(package.Items);
        Touch(package, userId);
        await SaveChangesAsync(ct);
        var after = Describe(package, DateTime.UtcNow);
        await WriteAuditAsync(delete ? "PackageDeleted" : active ? "PackageActivated" : "PackageDeactivated",
            id, userId, before, after);
        await transaction.CommitAsync(ct);
        return after;
    }

    private async Task<EducationPackage> FindForChangeAsync(int id, int revision, CancellationToken ct)
    {
        await PackageLocks.AcquireAsync(db, $"package-offer:{id}", ct);
        var package = await Offers.FirstOrDefaultAsync(x => x.Id == id, ct)
            ?? throw new PackageException("PackageNotFound");
        if (package.Revision != revision)
            throw new PackageException("PackageChanged");
        return package;
    }

    private static void Touch(EducationPackage package, int userId)
    {
        package.Revision++;
        package.UpdatedAt = DateTime.UtcNow;
        package.UpdatedBy = userId;
    }

    private async Task SaveChangesAsync(CancellationToken ct)
    {
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new PackageException("PackageChanged");
        }
    }

    private Task WriteAuditAsync(string operation, int id, int userId, PackageDto? before, PackageDto after)
        => audit.LogAsync(operation, userId, "", true, details: JsonSerializer.Serialize(new { before, after }),
            entityType: nameof(EducationPackage), entityId: id.ToString());

    internal static bool IsGroup(Course course) => course.SessionType.Code == "group";

    internal static bool IsEligible(Course course, int subjectId, bool allowsGroup)
        => course.IsActive && course.Status == CourseStatus.Published && course.CanIncludeInPackages && !course.IsFlexible
           && course.TeacherSubject.IsActive && course.SubjectId == subjectId
           && course.Subject is { IsActive: true, Domain.IsActive: true }
           && course.Sessions.Count > 0 && course.Sessions.All(x => x.DurationMinutes > 0)
           && (course.SessionType.Code == "individual" || (allowsGroup && IsGroup(course) && course.MaxStudents >= 2));

    internal static PackageDto Describe(EducationPackage package, DateTime now)
    {
        var courses = package.Items.OrderBy(x => x.SubjectId)
            .Select(x => DescribeCourse(x.Course, x.Subject, IsEligible(x.Course, x.SubjectId, package.AllowsGroup))).ToArray();
        var available = package.IsActive && !package.IsDeleted && package.SaleStartsAt <= now && now < package.SaleEndsAt
            && courses.Length > 0 && courses.All(x => x.IsEligible);
        return new(package.Id, package.Revision, package.NameAr, package.NameEn, package.DescriptionAr,
            package.DescriptionEn, PackageRules.Price(package.OriginalPrice, package.DiscountPercent),
            DateTime.SpecifyKind(package.SaleStartsAt, DateTimeKind.Utc),
            DateTime.SpecifyKind(package.SaleEndsAt, DateTimeKind.Utc),
            package.StudyDays, package.AllowsGroup, package.IsActive, available, courses);
    }

    private static PackageCourseDto DescribeCourse(Course course, Subject subject, bool eligible)
    {
        return new(subject.Id, subject.NameAr, subject.NameEn, subject.Domain.Code, subject.Domain.NameAr,
            subject.Domain.NameEn, course.Id, course.Title, course.TeacherId, IsGroup(course), course.MaxStudents,
            course.Sessions.Count, eligible,
            course.Sessions.OrderBy(x => x.SessionNumber).Select(x => new PackageSessionDto(x.SessionNumber, x.DurationMinutes)).ToArray());
    }
}
