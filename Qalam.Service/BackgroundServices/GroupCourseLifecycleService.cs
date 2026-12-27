using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Qalam.Data.Entity.Common.Enums;
using Qalam.Data.Helpers;
using Qalam.Infrastructure.context;
using Qalam.Service.Abstracts;

namespace Qalam.Service.BackgroundServices;

/// <summary>
/// Periodic sweep for Open Group cohort formation:
/// 1) confirm Forming cohorts that have reached MinStudents paid enrollments (backstop to the
///    inline check in PaymentConfirmationService), and
/// 2) at the registration deadline, dissolve + refund cohorts still below MinStudents.
/// Idempotent; transitions are guarded inside <see cref="IGroupCourseFormationService"/>.
/// </summary>
public class GroupCourseLifecycleService : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<GroupCourseLifecycleService> _logger;
    private readonly EnrollmentSettings _settings;

    public GroupCourseLifecycleService(
        IServiceScopeFactory scopeFactory,
        ILogger<GroupCourseLifecycleService> logger,
        IOptions<EnrollmentSettings> settings)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
        _settings = settings.Value;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var interval = Math.Max(1, _settings.ExpirationCheckIntervalMinutes);
        _logger.LogInformation("GroupCourseLifecycleService started. Check interval: {Minutes} minutes.", interval);

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await SweepAsync(stoppingToken);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error during open group cohort lifecycle sweep.");
            }

            await Task.Delay(TimeSpan.FromMinutes(interval), stoppingToken);
        }
    }

    private async Task SweepAsync(CancellationToken ct)
    {
        using var scope = _scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDBContext>();
        var formation = scope.ServiceProvider.GetRequiredService<IGroupCourseFormationService>();
        var now = DateTime.UtcNow;

        var formingCourseIds = await db.Courses.AsNoTracking()
            .Where(c => c.IsOpenGroup && c.GroupFormationStatus == GroupFormationStatus.Forming)
            .Select(c => new { c.Id, c.RegistrationDeadline })
            .ToListAsync(ct);

        foreach (var course in formingCourseIds)
        {
            if (ct.IsCancellationRequested) break;
            try
            {
                if (course.RegistrationDeadline.HasValue && course.RegistrationDeadline.Value <= now)
                {
                    // Deadline reached: confirm if at/above min, otherwise dissolve + refund.
                    await formation.SettleAtDeadlineAsync(course.Id, now, ct);
                }
                else
                {
                    // Still open: confirm early if the minimum has been reached.
                    await formation.TryConfirmAsync(course.Id, ct);
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to process open group cohort lifecycle for course {CourseId}.", course.Id);
            }
        }
    }
}
