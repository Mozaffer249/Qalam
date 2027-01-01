using EntityFrameworkCore.EncryptColumn.Extension;
using EntityFrameworkCore.EncryptColumn.Interfaces;
using EntityFrameworkCore.EncryptColumn.Util;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Qalam.Data.Commons;
using Qalam.Data.Entity.Identity;
using Qalam.Data.Entity.Education;
using Qalam.Data.Entity.Quran;
using Qalam.Data.Entity.Teaching;
using Qalam.Data.Entity.Common;
using Qalam.Data.Entity.Student;
using Qalam.Data.Entity.Teacher;
using Qalam.Data.Entity.Course;
using Qalam.Data.Entity.Session;
using Qalam.Data.Entity.Payment;
using Qalam.Data.Entity.Pricing;
using Qalam.Data.Entity.Messaging;
using Qalam.Data.Entity.Legal;
using Microsoft.Extensions.Configuration;
using System;
using System.Linq;
using System.Linq.Expressions;
using System.Reflection;

namespace Qalam.Infrastructure.context
{
    public class ApplicationDBContext : IdentityDbContext<User, Role, int, IdentityUserClaim<int>,
          IdentityUserRole<int>, IdentityUserLogin<int>, IdentityRoleClaim<int>,
          IdentityUserToken<int>>
    {
        private readonly IEncryptionProvider _encryptionProvider;

        public ApplicationDBContext(DbContextOptions<ApplicationDBContext> options, IConfiguration configuration) : base(options)
        {
            var encryptionKey = configuration["EncryptionSettings:Key"];
            if (string.IsNullOrEmpty(encryptionKey))
                throw new InvalidOperationException("EncryptionSettings:Key is not configured. Set it in appsettings.json or environment variables.");
            _encryptionProvider = new GenerateEncryptionProvider(encryptionKey);
        }

        // Identity DbSets
        public DbSet<UserRefreshToken> UserRefreshTokens { get; set; }
        public DbSet<LoginSession> LoginSessions { get; set; }
        public DbSet<TrustedDevice> TrustedDevices { get; set; }
        public DbSet<AuditLog> AuditLogs { get; set; }
        public DbSet<SecurityEvent> SecurityEvents { get; set; }
        public DbSet<PasswordHistory> PasswordHistories { get; set; }
        public DbSet<TwoFactorRecoveryCode> TwoFactorRecoveryCodes { get; set; }
        public DbSet<UserNotificationPreferences> UserNotificationPreferences { get; set; }
        public DbSet<EmailConfirmationOtp> EmailConfirmationOtps { get; set; }
        public DbSet<PhoneConfirmationOtp> PhoneConfirmationOtps { get; set; }
        public DbSet<LoginOtp> LoginOtps { get; set; }
        public DbSet<PasswordResetOtp> PasswordResetOtps { get; set; }
        public DbSet<IpLoginAttempt> IpLoginAttempts { get; set; }
        public DbSet<ReviewerAccount> ReviewerAccounts { get; set; }

        // Education Schema DbSets
        public DbSet<EducationDomain> EducationDomains { get; set; }
        public DbSet<Curriculum> Curriculums { get; set; }
        public DbSet<EducationLevel> EducationLevels { get; set; }
        public DbSet<Grade> Grades { get; set; }
        public DbSet<AcademicTerm> AcademicTerms { get; set; }
        public DbSet<Subject> Subjects { get; set; }
        public DbSet<WritableFilterSlot> WritableFilterSlots { get; set; }
        public DbSet<WritableFilterValue> WritableFilterValues { get; set; }
        public DbSet<ContentUnit> ContentUnits { get; set; }
        public DbSet<Lesson> Lessons { get; set; }
        public DbSet<University> Universities { get; set; }
        public DbSet<College> Colleges { get; set; }
        public DbSet<Department> Departments { get; set; }
        public DbSet<AcademicProgram> AcademicPrograms { get; set; }

        // Quran Schema DbSets
        public DbSet<QuranLevel> QuranLevels { get; set; }
        public DbSet<QuranContentType> QuranContentTypes { get; set; }
        public DbSet<QuranPart> QuranParts { get; set; }
        public DbSet<QuranSurah> QuranSurahs { get; set; }

        // Teaching Schema DbSets
        public DbSet<TeachingMode> TeachingModes { get; set; }
        public DbSet<SessionType> SessionTypes { get; set; }
        public DbSet<DomainTeachingMode> DomainTeachingModes { get; set; }
        public DbSet<EducationRule> EducationRules { get; set; }

        // Common Schema DbSets
        public DbSet<Location> Locations { get; set; }
        public DbSet<Nationality> Nationalities { get; set; }
        public DbSet<ContactMessage> ContactMessages { get; set; }
        public DbSet<TimeSlot> TimeSlots { get; set; }
        public DbSet<SystemSetting> SystemSettings { get; set; }
        public DbSet<DayOfWeekMaster> DaysOfWeek { get; set; }

        // Legal Schema DbSets
        public DbSet<LegalDocument> LegalDocuments { get; set; }
        public DbSet<LegalDocumentVersion> LegalDocumentVersions { get; set; }
        public DbSet<LegalDocumentSection> LegalDocumentSections { get; set; }
        public DbSet<UserLegalConsent> UserLegalConsents { get; set; }

        // Student Schema DbSets
        public DbSet<Student> Students { get; set; }
        public DbSet<StudentFreeTrialConsumption> StudentFreeTrialConsumptions { get; set; }
        public DbSet<Guardian> Guardians { get; set; }

        // Teacher Schema DbSets
        public DbSet<Teacher> Teachers { get; set; }
        public DbSet<TeacherLevel> TeacherLevels { get; set; }
        public DbSet<TeacherDomainPricing> TeacherDomainPricings { get; set; }
        public DbSet<TeacherLevelUpgradeSuggestion> TeacherLevelUpgradeSuggestions { get; set; }
        public DbSet<TeacherDocument> TeacherDocuments { get; set; }
        public DbSet<TeacherSubject> TeacherSubjects { get; set; }
        public DbSet<TeacherSubjectUnit> TeacherSubjectUnits { get; set; }
        public DbSet<TeacherSubjectQuranContentType> TeacherSubjectQuranContentTypes { get; set; }
        public DbSet<TeacherSubjectQuranLevel> TeacherSubjectQuranLevels { get; set; }
        public DbSet<TeacherSubjectEducationLevel> TeacherSubjectEducationLevels { get; set; }
        public DbSet<TeacherSubjectGrade> TeacherSubjectGrades { get; set; }
        public DbSet<TeacherSubjectWritableFilter> TeacherSubjectWritableFilters { get; set; }
        public DbSet<TeacherSubjectFieldLevel> TeacherSubjectFieldLevels { get; set; }
        public DbSet<TeacherAvailability> TeacherAvailabilities { get; set; }
        public DbSet<TeacherAvailabilityException> TeacherAvailabilityExceptions { get; set; }
        public DbSet<TeacherArea> TeacherAreas { get; set; }
        public DbSet<TeacherReview> TeacherReviews { get; set; }
        public DbSet<TeacherAuditLog> TeacherAuditLogs { get; set; }
        public DbSet<TeacherRegistrationRequirement> TeacherRegistrationRequirements { get; set; }
        public DbSet<TeacherRegistrationSubmission> TeacherRegistrationSubmissions { get; set; }
        public DbSet<TeacherDomainQuestion> TeacherDomainQuestions { get; set; }
        public DbSet<TeacherDomainQuestionSubmission> TeacherDomainQuestionSubmissions { get; set; }
        public DbSet<TeacherDomainQuestionSubmissionDocument> TeacherDomainQuestionSubmissionDocuments { get; set; }
        public DbSet<TeacherDomainApproval> TeacherDomainApprovals { get; set; }
        public DbSet<TeacherContentFolder> TeacherContentFolders { get; set; }
        public DbSet<TeacherContentItem> TeacherContentItems { get; set; }
        public DbSet<SessionContentLink> SessionContentLinks { get; set; }
        public DbSet<CourseSessionContentLink> CourseSessionContentLinks { get; set; }
        public DbSet<SessionHomeworkAssignment> SessionHomeworkAssignments { get; set; }
        public DbSet<SessionHomeworkFileLink> SessionHomeworkFileLinks { get; set; }

        // Course Schema DbSets
        public DbSet<Course> Courses { get; set; }
        public DbSet<CourseEnrollmentRequest> CourseEnrollmentRequests { get; set; }
        public DbSet<CourseRequestSelectedAvailability> CourseRequestSelectedAvailabilities { get; set; }
        public DbSet<CourseRequestSelectedSessionSlot> CourseRequestSelectedSessionSlots { get; set; }
        public DbSet<CourseRequestSelectedSessionSlotUnit> CourseRequestSelectedSessionSlotUnits { get; set; }
        public DbSet<EnrollmentSelectedSessionSlot> EnrollmentSelectedSessionSlots { get; set; }
        public DbSet<EnrollmentSelectedSessionSlotUnit> EnrollmentSelectedSessionSlotUnits { get; set; }
        public DbSet<CourseRequestGroupMember> CourseRequestGroupMembers { get; set; }
        public DbSet<CourseRequestProposedSession> CourseRequestProposedSessions { get; set; }
        public DbSet<CourseRequestProposedSessionUnit> CourseRequestProposedSessionUnits { get; set; }
        public DbSet<CourseSession> CourseSessions { get; set; }
        public DbSet<CourseSessionUnit> CourseSessionUnits { get; set; }
        public DbSet<CourseGroupSession> CourseGroupSessions { get; set; }
        public DbSet<Qalam.Data.Entity.Packages.EducationPackage> EducationPackages { get; set; }
        public DbSet<Qalam.Data.Entity.Packages.EducationPackageItem> EducationPackageItems { get; set; }
        public DbSet<Qalam.Data.Entity.Packages.PackageSubscription> PackageSubscriptions { get; set; }
        public DbSet<Enrollment> Enrollments { get; set; }
        public DbSet<EnrollmentParticipant> EnrollmentParticipants { get; set; }
        public DbSet<CourseSchedule> CourseSchedules { get; set; }
        public DbSet<SessionAttendance> SessionAttendances { get; set; }
        public DbSet<SessionLivePresenceEvent> SessionLivePresenceEvents { get; set; }
        public DbSet<SessionComplaint> SessionComplaints { get; set; }
        public DbSet<SessionComplaintAttachment> SessionComplaintAttachments { get; set; }
        public DbSet<SessionAuditLog> SessionAuditLogs { get; set; }

        // Unified complaint hub (schema "complaint")
        public DbSet<Qalam.Data.Entity.Complaint.Complaint> Complaints { get; set; }
        public DbSet<Qalam.Data.Entity.Complaint.ComplaintAttachment> ComplaintAttachments { get; set; }
        public DbSet<Qalam.Data.Entity.Complaint.ComplaintTimelineEntry> ComplaintTimelineEntries { get; set; }

        // Session Schema DbSets (legacy placeholder — kept for production data; not used by new code)
        public DbSet<SessionRequest> SessionRequests { get; set; }
        public DbSet<SessionRequestOffer> SessionRequestOffers { get; set; }
        public DbSet<Session> Sessions { get; set; }
        public DbSet<ScheduledSession> ScheduledSessions { get; set; }

        // Open Session Request DbSets (Scenario 2 — schema "sr")
        public DbSet<Qalam.Data.Entity.OpenSessionRequests.OpenSessionRequest> OpenSessionRequests { get; set; }
        public DbSet<Qalam.Data.Entity.OpenSessionRequests.OpenSessionRequestSession> OpenSessionRequestSessions { get; set; }
        public DbSet<Qalam.Data.Entity.OpenSessionRequests.OpenSessionRequestSessionUnit> OpenSessionRequestSessionUnits { get; set; }
        public DbSet<Qalam.Data.Entity.OpenSessionRequests.OpenSessionRequestAttachment> OpenSessionRequestAttachments { get; set; }
        public DbSet<Qalam.Data.Entity.OpenSessionRequests.OpenSessionRequestInvitation> OpenSessionRequestInvitations { get; set; }
        public DbSet<Qalam.Data.Entity.OpenSessionRequests.OpenSessionRequestTarget> OpenSessionRequestTargets { get; set; }
        public DbSet<Qalam.Data.Entity.OpenSessionRequests.OpenSessionOffer> OpenSessionOffers { get; set; }
        public DbSet<Qalam.Data.Entity.OpenSessionRequests.OfferConversation> OfferConversations { get; set; }
        public DbSet<Qalam.Data.Entity.OpenSessionRequests.OfferMessage> OfferMessages { get; set; }

        // Enrollment conversations (teacher ↔ student for an active enrollment)
        public DbSet<Qalam.Data.Entity.Course.EnrollmentConversation> EnrollmentConversations { get; set; }
        public DbSet<Qalam.Data.Entity.Course.EnrollmentConversationMessage> EnrollmentConversationMessages { get; set; }

        // Payment Schema DbSets
        public DbSet<PricingMarket> PricingMarkets { get; set; }
        public DbSet<DomainSessionPrice> DomainSessionPrices { get; set; }
        public DbSet<PricingSnapshot> PricingSnapshots { get; set; }
        public DbSet<Payment> Payments { get; set; }
        public DbSet<PaymentItem> PaymentItems { get; set; }
        public DbSet<EnrollmentPayment> EnrollmentPayments { get; set; }
        public DbSet<Refund> Refunds { get; set; }
        public DbSet<StudentWallet> StudentWallets { get; set; }
        public DbSet<WalletTransaction> WalletTransactions { get; set; }
        public DbSet<PaymentTransactionEvent> PaymentTransactionEvents { get; set; }
        public DbSet<PaymentReconciliationRun> PaymentReconciliationRuns { get; set; }
        public DbSet<TeacherEarningLine> TeacherEarningLines { get; set; }
        public DbSet<PayoutBatch> PayoutBatches { get; set; }
        public DbSet<PayoutItem> PayoutItems { get; set; }
        public DbSet<TeacherBalanceAdjustment> TeacherBalanceAdjustments { get; set; }
        public DbSet<TeacherDisciplinaryRecord> TeacherDisciplinaryRecords { get; set; }
        public DbSet<PolicyVersion> PolicyVersions { get; set; }
        public DbSet<PolicyCase> PolicyCases { get; set; }

        // LRS DbSets
        public DbSet<Qalam.Data.Entity.LRS.LrsStatementLog> LrsStatementLogs { get; set; }

        // Messaging Schema DbSets
        public DbSet<MessageLog> MessageLogs { get; set; }
        public DbSet<EmailSuppression> EmailSuppressions { get; set; }
        public DbSet<EmailDeliveryEvent> EmailDeliveryEvents { get; set; }
        public DbSet<UserDeviceToken> UserDeviceTokens { get; set; }
        public DbSet<UserNotification> UserNotifications { get; set; }

        protected override void OnModelCreating(ModelBuilder builder)
        {
            base.OnModelCreating(builder);

            // Apply all entity configurations from the Infrastructure project
            builder.ApplyConfigurationsFromAssembly(Assembly.GetExecutingAssembly());

            // Identity table mappings
            builder.Entity<User>().ToTable("Users", "security");
            builder.Entity<Role>().ToTable("Roles", "security");
            builder.Entity<IdentityUserRole<int>>().ToTable("UserRoles", "security");
            builder.Entity<IdentityUserClaim<int>>().ToTable("UserClaims", "security");
            builder.Entity<IdentityUserLogin<int>>().ToTable("UserLogins", "security");
            builder.Entity<IdentityRoleClaim<int>>().ToTable("RoleClaims", "security");
            builder.Entity<IdentityUserToken<int>>().ToTable("UserTokens", "security");

            // Messaging table mapping
            builder.Entity<MessageLog>(entity =>
            {
                entity.ToTable("MessageLogs", "messaging");
                entity.HasKey(e => e.Id);
                entity.HasIndex(e => e.MessageId).IsUnique();
                entity.HasIndex(e => e.QueuedAt);
                entity.HasIndex(e => e.Status);
                entity.Property(e => e.MessageId).IsRequired().HasMaxLength(100);
                entity.Property(e => e.Recipient).IsRequired().HasMaxLength(500);
                entity.Property(e => e.Subject).HasMaxLength(500);
                entity.Property(e => e.ErrorMessage).HasMaxLength(2000);
            });

            // LRS table mapping
            builder.Entity<Qalam.Data.Entity.LRS.LrsStatementLog>(entity =>
            {
                entity.ToTable("LrsStatementLogs", "lrs");
                entity.HasKey(e => e.Id);
                entity.HasIndex(e => e.StatementId);
                entity.HasIndex(e => e.Status);
                entity.HasIndex(e => e.CreatedAt);
                entity.HasIndex(e => new { e.SourceEntityType, e.SourceEntityId });
            });

            // Apply encryption
            builder.UseEncryption(_encryptionProvider);

            // Apply global query filters for soft delete
            ApplySoftDeleteQueryFilters(builder);
        }

        private void ApplySoftDeleteQueryFilters(ModelBuilder builder)
        {
            foreach (var entityType in builder.Model.GetEntityTypes())
            {
                if (typeof(SoftDeletableEntity).IsAssignableFrom(entityType.ClrType))
                {
                    var parameter = Expression.Parameter(entityType.ClrType, "e");
                    var property = Expression.Property(parameter, nameof(SoftDeletableEntity.IsDeleted));
                    var filter = Expression.Lambda(Expression.Equal(property, Expression.Constant(false)), parameter);

                    entityType.SetQueryFilter(filter);
                }
            }
        }
    }
}
