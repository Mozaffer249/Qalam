using Microsoft.Extensions.DependencyInjection;
using Qalam.Infrastructure.Abstracts;
using Qalam.Infrastructure.InfrastructureBases;
using Qalam.Infrastructure.Repositories;
using Qalam.Infrastructure.Seeder;

namespace Qalam.Infrastructure
{
    public static class ModuleInfrastructureDependencies
    {
        public static IServiceCollection AddInfrastructureDependencies(this IServiceCollection services)
        {
            // Generic Repository
            services.AddTransient(typeof(IGenericRepositoryAsync<>), typeof(GenericRepositoryAsync<>));

            // Identity Repositories
            services.AddTransient<IRefreshTokenRepository, RefreshTokenRepository>();
            services.AddTransient<IPhoneOtpRepository, PhoneOtpRepository>();
            services.AddTransient<ILoginOtpRepository, LoginOtpRepository>();
            services.AddTransient<IReviewerAccountRepository, ReviewerAccountRepository>();
            services.AddTransient<ISystemSettingRepository, SystemSettingRepository>();
            services.AddTransient<IUserNotificationPreferencesRepository, UserNotificationPreferencesRepository>();
            services.AddTransient<IUserDeviceTokenRepository, UserDeviceTokenRepository>();

            // Teacher Repositories
            services.AddTransient<ITeacherRepository, TeacherRepository>();
            services.AddTransient<ITeacherDocumentRepository, TeacherDocumentRepository>();
            services.AddTransient<INationalityRepository, NationalityRepository>();
            services.AddTransient<IContactMessageRepository, ContactMessageRepository>();
            services.AddTransient<ILegalDocumentRepository, LegalDocumentRepository>();
            services.AddTransient<ILegalConsentRepository, LegalConsentRepository>();
            services.AddTransient<ITeacherRegistrationRequirementRepository, TeacherRegistrationRequirementRepository>();
            services.AddTransient<ITeacherRegistrationSubmissionRepository, TeacherRegistrationSubmissionRepository>();
            services.AddTransient<ITeacherDomainQuestionRepository, TeacherDomainQuestionRepository>();
            services.AddTransient<ITeacherDomainQuestionSubmissionRepository, TeacherDomainQuestionSubmissionRepository>();
            services.AddTransient<ITeacherDomainApprovalRepository, TeacherDomainApprovalRepository>();
            services.AddTransient<ITeacherSubjectRepository, TeacherSubjectRepository>();
            services.AddTransient<ITeacherAvailabilityRepository, TeacherAvailabilityRepository>();
            services.AddTransient<ITeacherAreaRepository, TeacherAreaRepository>();

            // Education Repositories
            services.AddTransient<IEducationDomainRepository, EducationDomainRepository>();
            services.AddTransient<ICurriculumRepository, CurriculumRepository>();
            services.AddTransient<IEducationLevelRepository, EducationLevelRepository>();
            services.AddTransient<IGradeRepository, GradeRepository>();
            services.AddTransient<IAcademicTermRepository, AcademicTermRepository>();
            services.AddTransient<ISubjectRepository, SubjectRepository>();
            services.AddTransient<IWritableFilterRepository, WritableFilterRepository>();
            services.AddTransient<IContentUnitRepository, ContentUnitRepository>();
            services.AddTransient<ILessonRepository, LessonRepository>();
            services.AddTransient<IUniversityRepository, UniversityRepository>();
            services.AddTransient<ICollegeRepository, CollegeRepository>();
            services.AddTransient<IDepartmentRepository, DepartmentRepository>();
            services.AddTransient<IAcademicProgramRepository, AcademicProgramRepository>();

            // Quran Repositories
            services.AddTransient<IQuranLevelRepository, QuranLevelRepository>();
            services.AddTransient<IQuranContentTypeRepository, QuranContentTypeRepository>();

            // Teaching Repositories
            services.AddTransient<ITeachingModeRepository, TeachingModeRepository>();
            services.AddTransient<ISessionTypeRepository, SessionTypeRepository>();

            // Student / Guardian Repositories
            services.AddTransient<IStudentRepository, StudentRepository>();
            services.AddTransient<IGuardianRepository, GuardianRepository>();

            // Course Repositories
            services.AddTransient<ICourseRepository, CourseRepository>();
            services.AddTransient<ICourseEnrollmentRequestRepository, CourseEnrollmentRequestRepository>();
            services.AddTransient<IEnrollmentRepository, EnrollmentRepository>();
            services.AddTransient<IEnrollmentParticipantRepository, EnrollmentParticipantRepository>();
            services.AddTransient<ICourseScheduleRepository, CourseScheduleRepository>();
            services.AddTransient<ICourseSessionUnitRepository, CourseSessionUnitRepository>();

            // Payment Repositories
            services.AddTransient<IPaymentRepository, PaymentRepository>();
            services.AddTransient<IEnrollmentPaymentRepository, EnrollmentPaymentRepository>();
            services.AddTransient<IPaymentTransactionEventRepository, PaymentTransactionEventRepository>();
            services.AddTransient<IPaymentReconciliationRunRepository, PaymentReconciliationRunRepository>();

            // Common Repositories
            services.AddTransient<ITimeSlotRepository, TimeSlotRepository>();
            services.AddTransient<IDayOfWeekRepository, DayOfWeekRepository>();

            // Messaging Repositories
            services.AddTransient<IMessageLogRepository, MessageLogRepository>();

            // Open Session Request Repositories (Scenario 2)
            services.AddTransient<IOpenSessionRequestRepository, OpenSessionRequestRepository>();
            services.AddTransient<IOpenSessionRequestTargetRepository, OpenSessionRequestTargetRepository>();
            services.AddTransient<IOpenSessionOfferRepository, OpenSessionOfferRepository>();
            services.AddTransient<ITeacherDashboardReadRepository, TeacherDashboardReadRepository>();
            services.AddTransient<ISessionAuditLogRepository, SessionAuditLogRepository>();
            services.AddTransient<ISessionComplaintRepository, SessionComplaintRepository>();
            services.AddTransient<IComplaintRepository, ComplaintRepository>();
            services.AddTransient<IAdminSessionReadRepository, AdminSessionReadRepository>();
            services.AddTransient<IStudentSessionReadRepository, StudentSessionReadRepository>();
            services.AddTransient<IOfferConversationRepository, OfferConversationRepository>();
            services.AddTransient<IEnrollmentConversationRepository, EnrollmentConversationRepository>();
            services.AddTransient<ILrsStatementLogRepository, LrsStatementLogRepository>();

            // Pricing Repositories
            services.AddTransient<IDomainSessionPriceRepository, DomainSessionPriceRepository>();
            services.AddTransient<IPricingMarketRepository, PricingMarketRepository>();
            services.AddTransient<ITeacherLevelRepository, TeacherLevelRepository>();
            services.AddTransient<ITeacherDomainPricingRepository, TeacherDomainPricingRepository>();
            services.AddTransient<IPricingSnapshotRepository, PricingSnapshotRepository>();
            services.AddTransient<ITeacherLevelUpgradeSuggestionRepository, TeacherLevelUpgradeSuggestionRepository>();

            // Finance Repositories
            services.AddTransient<IRefundRepository, RefundRepository>();
            services.AddTransient<IStudentWalletRepository, StudentWalletRepository>();
            services.AddTransient<IPayoutRepository, PayoutRepository>();
            services.AddTransient<IAdminFinanceReadRepository, AdminFinanceReadRepository>();
            services.AddTransient<ITeacherFinanceImpactRepository, TeacherFinanceImpactRepository>();
            services.AddTransient<ITeacherLedgerReadRepository, TeacherLedgerReadRepository>();
            services.AddTransient<IPolicyVersionRepository, PolicyVersionRepository>();
            services.AddTransient<IPolicyCaseRepository, PolicyCaseRepository>();

            // Database Seeder
            services.AddTransient<DatabaseSeeder>();
            services.AddTransient<RoleSeeder>();
            services.AddTransient<UserSeeder>();

            return services;
        }
    }
}

