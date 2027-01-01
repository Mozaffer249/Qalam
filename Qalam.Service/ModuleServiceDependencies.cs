using Qalam.Service.Packages;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Qalam.Infrastructure.Abstracts;
using Qalam.Service.Abstracts;
using Qalam.Service.Implementations;
using Qalam.Service.Implementations.LRS;
using Qalam.Service.Repositories;

namespace Qalam.Service
{
    public static class ModuleServiceDependencies
    {
        public static IServiceCollection AddServiceDependencies(this IServiceCollection services, IConfiguration configuration)
        {
            // Authentication & Security services
            services.AddTransient<IAuthenticationService, AuthenticationService>();
            services.AddTransient<ITwoFactorAuthenticationService, TwoFactorAuthenticationService>();
            services.AddSingleton<IRateLimitingService, RateLimitingService>();
            services.AddTransient<IAuditService, AuditService>();
            services.AddSingleton<ILegalContentSanitizer, LegalContentSanitizer>();
            services.AddTransient<ILegalConsentService, LegalConsentService>();
            services.AddTransient<ISessionManagementService, SessionManagementService>();
            services.AddTransient<IPasswordSecurityService, PasswordSecurityService>();
            services.AddTransient<ISecurityNotificationService, SecurityNotificationService>();
            services.AddTransient<IRiskAssessmentService, RiskAssessmentService>();

            // Messaging Services
            services.AddSingleton<IRabbitMQService, RabbitMQService>();
            services.AddTransient<IEmailService, EmailService>();
            services.AddTransient<ISmsService, SmsService>();
            services.AddTransient<IPushNotificationService, PushNotificationService>();
            services.AddTransient<IMessageTrackingService, MessageTrackingService>();
            services.AddSingleton<IEmailDeliverabilityChecker, EmailDeliverabilityChecker>();
            services.AddScoped<IEmailSuppressionService, EmailSuppressionService>();
            services.AddScoped<IResendWebhookService, ResendWebhookService>();
            services.AddScoped<IChatEmailNotifier, ChatEmailNotifier>();

            // Teacher Registration Services
            services.AddTransient<IOtpService, OtpService>();
            services.AddTransient<IAuthLoginOtpHelper, AuthLoginOtpHelper>();
            services.AddScoped<IAuthSettingsProvider, AuthSettingsProvider>();
            services.AddScoped<ITeacherAccessSettingsProvider, TeacherAccessSettingsProvider>();
            services.AddScoped<IOsrNotificationSettingsProvider, OsrNotificationSettingsProvider>();
            services.AddTransient<IFileStorageService, FileStorageService>();
            services.AddSingleton<IStoragePublicUrlProvider, StoragePublicUrlProvider>();
            services.AddSingleton<IMediaUrlResolver, MediaUrlResolver>();
            services.AddTransient<ITeacherRegistrationService, TeacherRegistrationService>();
            services.AddTransient<ITeacherRegistrationSubmitService, TeacherRegistrationSubmitService>();
            services.AddTransient<ITeacherManagementService, TeacherManagementService>();
            services.AddTransient<ITeacherAccountDeletionService, TeacherAccountDeletionService>();
            services.AddTransient<ITeacherSubjectAdminService, TeacherSubjectAdminService>();
            services.AddTransient<INationalityProvider, NationalityProvider>();
            services.AddTransient<IReviewerAccountProvider, ReviewerAccountProvider>();
            services.AddTransient<ITeacherRegistrationRequirementProvider, TeacherRegistrationRequirementProvider>();
            services.AddTransient<ITeacherRegistrationCompletionService, TeacherRegistrationCompletionService>();
            services.AddTransient<ITeacherRegistrationStatusService, TeacherRegistrationStatusService>();
            services.AddTransient<ITeacherLifecycleEmailService, TeacherLifecycleEmailService>();
            services.AddTransient<ITeacherDomainQuestionProvider, TeacherDomainQuestionProvider>();
            services.AddTransient<ITeacherDomainQuestionSubmitService, TeacherDomainQuestionSubmitService>();
            services.AddTransient<ITeacherDomainQuestionStatusService, TeacherDomainQuestionStatusService>();
            services.AddTransient<ITeacherDomainSubjectCascadeService, TeacherDomainSubjectCascadeService>();
            services.AddTransient<ITeacherDomainApprovalService, TeacherDomainApprovalService>();
            services.AddTransient<ITeacherReviewCorrectionService, TeacherReviewCorrectionService>();

            // Enum Services
            services.AddTransient<IEnumService, EnumService>();

            // Add memory cache for rate limiting and IP blocking
            services.AddMemoryCache();

            // Education Management Services
            services.AddTransient<IEducationDomainService, EducationDomainService>();
            services.AddTransient<ICurriculumService, CurriculumService>();
            services.AddTransient<IGradeService, GradeService>();
            services.AddTransient<ISubjectService, SubjectService>();
            services.AddTransient<IContentManagementService, ContentManagementService>();
            services.AddTransient<IQuranService, QuranService>();
            services.AddTransient<ITeachingConfigurationService, TeachingConfigurationService>();
            services.AddTransient<IEducationFilterService, EducationFilterService>();
            services.AddTransient<IEducationDeleteGuardService, EducationDeleteGuardService>();
            services.AddTransient<ITeacherCourseService, TeacherCourseService>();
            services.AddTransient<ITeacherEnrollmentService, TeacherEnrollmentService>();
            services.AddTransient<ITeacherSubjectRepertoireService, TeacherSubjectRepertoireService>();
            services.AddTransient<ITeacherContentService, TeacherContentService>();

            // Course / Schedule Services
            services.AddTransient<IScheduleGenerationService, ScheduleGenerationService>();
            services.AddTransient<ITeacherAvailabilityCalendarService, TeacherAvailabilityCalendarService>();
            services.AddTransient<IEnrollmentApprovalService, EnrollmentApprovalService>();
            services.AddTransient<IGuardianChildrenService, GuardianChildrenService>();
            services.AddTransient<IUserProfileService, UserProfileService>();
            services.AddTransient<IAccountDeactivationGuardService, AccountDeactivationGuardService>();
            services.AddTransient<IAccountDeactivationService, AccountDeactivationService>();
            services.AddTransient<INotificationPreferenceService, NotificationPreferenceService>();
            services.AddTransient<IAuthDeviceTokenRegistrar, AuthDeviceTokenRegistrar>();
            services.AddTransient<IStudentEnrollmentQueryService, StudentEnrollmentQueryService>();
            services.AddTransient<ISessionLifecycleService, SessionLifecycleHelper>();
            services.AddTransient<ISessionPresenceService, SessionPresenceService>();
            services.AddTransient<ISessionReviewService, SessionReviewService>();
            services.AddTransient<IRefundService, RefundService>();
            services.AddScoped<IGroupCourseFormationService, GroupCourseFormationService>();
            services.AddTransient<IStudentWalletService, StudentWalletService>();
            services.AddTransient<IStudentIdentityService, StudentIdentityService>();
            services.AddTransient<IPolicyResolver, PolicyResolver>();
            services.AddSingleton<ICancellationPolicyEngine, CancellationPolicyEngine>();
            services.AddTransient<IPolicyAdminService, PolicyAdminService>();
            services.AddTransient<IPolicyContextBuilder, PolicyContextBuilder>();
            services.AddTransient<IPolicyCaseExecutor, PolicyCaseExecutor>();
            services.AddTransient<IReplacementScheduleService, ReplacementScheduleService>();
            services.AddTransient<ISessionPolicyService, SessionPolicyService>();
            services.AddTransient<IPolicyCaseAdminService, PolicyCaseAdminService>();
            services.AddTransient<INotificationDispatcher, NotificationDispatcher>();
            services.AddSingleton<INotificationCopyFactory, NotificationCopyFactory>();
            services.AddTransient<IPolicyNotificationService, PolicyNotificationService>();
            services.AddTransient<IUserNotificationService, UserNotificationService>();
            services.AddTransient<IPaymentConfirmationService, PaymentConfirmationService>();
            services.AddTransient<IPaymentIntentService, PaymentIntentService>();
            services.AddHttpClient("AppleIap");
            services.AddTransient<IPaymentWebhookService, PaymentWebhookService>();
            services.AddTransient<IPaymentTransactionEventService, PaymentTransactionEventService>();
            services.AddTransient<IPaymentReconciliationService, PaymentReconciliationService>();
            services.AddTransient<IAdminPaymentAuditService, AdminPaymentAuditService>();
            services.AddScoped<IPaymentGatewaySettingsProvider, PaymentGatewaySettingsProvider>();
            services.AddScoped<IPaymentGatewayResolver, PaymentGatewayResolver>();

            services.AddHttpClient<MoyasarPaymentGateway>();
            services.AddHttpClient<PayTabsPaymentGateway>();
            services.AddHttpClient<HyperPayPaymentGateway>();
            services.AddHttpClient<StripePaymentGateway>();
            services.AddTransient<MockPaymentGateway>();
            services.AddTransient<AppleIapPaymentGateway>();

            services.AddTransient<IPaymentGateway>(sp => sp.GetRequiredService<MockPaymentGateway>());
            services.AddTransient<IPaymentGateway>(sp => sp.GetRequiredService<MoyasarPaymentGateway>());
            services.AddTransient<IPaymentGateway>(sp => sp.GetRequiredService<PayTabsPaymentGateway>());
            services.AddTransient<IPaymentGateway>(sp => sp.GetRequiredService<HyperPayPaymentGateway>());
            services.AddTransient<IPaymentGateway>(sp => sp.GetRequiredService<StripePaymentGateway>());
            services.AddTransient<IPaymentGateway>(sp => sp.GetRequiredService<AppleIapPaymentGateway>());
            services.AddTransient<IAdminFinanceService, AdminFinanceService>();
            services.AddTransient<IAdminFinanceTransactionService, AdminFinanceTransactionService>();
            services.AddTransient<ITeacherFinanceImpactService, TeacherFinanceImpactService>();
            services.AddTransient<IAdminEnrollmentQueryService, AdminEnrollmentQueryService>();
            services.AddTransient<IAdminSessionActionService, AdminSessionActionService>();
            services.AddTransient<ISessionAuditService, SessionAuditService>();
            services.AddTransient<ISessionComplaintService, SessionComplaintService>();
            services.AddTransient<IComplaintService, ComplaintService>();
            services.AddTransient<IComplaintResolutionOrchestrator, ComplaintResolutionOrchestrator>();
            services.AddTransient<IEnrollmentCancellationService, EnrollmentCancellationService>();
            services.AddTransient<IEnrollmentCompletionService, EnrollmentCompletionService>();
            services.AddTransient<ITeacherEarningService, TeacherEarningService>();
            services.AddTransient<ITeacherEarningRecomputeService, TeacherEarningRecomputeService>();
            services.AddTransient<ITeacherFinanceDetailService, TeacherFinanceDetailService>();
            services.AddTransient<ITeacherEnrollmentFinanceListBuilder, TeacherEnrollmentFinanceListBuilder>();
            services.AddTransient<IPayoutService, PayoutService>();

            // Live session (RTC) — swap via LiveSession:Provider + new ILiveSessionProvider impl
            services.Configure<Qalam.Data.Helpers.LiveSessionSettings>(
                configuration.GetSection(Qalam.Data.Helpers.LiveSessionSettings.SectionName));
            services.AddTransient<LiveKitLiveSessionProvider>();
            services.AddTransient<ILiveSessionProvider>(sp =>
            {
                var settings = sp.GetRequiredService<Microsoft.Extensions.Options.IOptions<Qalam.Data.Helpers.LiveSessionSettings>>().Value;
                var provider = settings.Provider ?? LiveKitLiveSessionProvider.Name;
                if (provider.Equals(LiveKitLiveSessionProvider.Name, StringComparison.OrdinalIgnoreCase))
                    return sp.GetRequiredService<LiveKitLiveSessionProvider>();

                throw new InvalidOperationException(
                    $"Unsupported live session provider '{provider}'. Implement ILiveSessionProvider and register it.");
            });
            services.AddTransient<ILiveSessionAccessService, LiveSessionAccessService>();
            services.AddTransient<ILivePresenceWebhookService, LivePresenceWebhookService>();

            // Open Session Request services (Scenario 2)
            services.AddTransient<ITeacherMatchingService, TeacherMatchingService>();
            services.AddTransient<IOpenSessionRequestTargetingService, OpenSessionRequestTargetingService>();
            services.AddTransient<ITargetedOpenSessionRequestValidator, TargetedOpenSessionRequestValidator>();
            services.AddTransient<IOfferConversationService, OfferConversationService>();
            services.AddTransient<IOpenSessionOfferAcceptanceService, OpenSessionOfferAcceptanceService>();
            services.AddTransient<IOpenSessionRequestPublishService, OpenSessionRequestPublishService>();
            services.AddTransient<IStudentInvitationInboxService, StudentInvitationInboxService>();
            services.AddTransient<IOpenSessionRequestReleaseService, OpenSessionRequestReleaseService>();
            services.AddTransient<ISessionAvailabilityMatchService, SessionAvailabilityMatchService>();

            // Apple IAP
            services.Configure<Qalam.Data.Helpers.AppleIapSettings>(
                configuration.GetSection(Qalam.Data.Helpers.AppleIapSettings.SectionName));
            var iapBootCheck = configuration
                .GetSection(Qalam.Data.Helpers.AppleIapSettings.SectionName)
                .Get<Qalam.Data.Helpers.AppleIapSettings>();
            if (iapBootCheck is { TrustIntentTokenInSandbox: true, UseSandbox: false })
            {
                throw new InvalidOperationException(
                    "AppleIapSettings__TrustIntentTokenInSandbox=true is only allowed when " +
                    "AppleIapSettings__UseSandbox=true. Refusing to start to prevent accepting " +
                    "unverified transactions in production.");
            }
            services.AddSingleton<Qalam.Service.Security.Apple.IAppleJwsVerifier,
                Qalam.Service.Security.Apple.AppleJwsVerifier>();
            services.AddTransient<IAppleIapService, AppleIapService>();
            services.AddTransient<IAppleIapRefundReversalService, AppleIapRefundReversalService>();

            // Push fan-out to a single user's active devices (used by chat sites)
            services.AddTransient<IUserPushFanoutService, UserPushFanoutService>();

            // LRS / xAPI
            services.Configure<Qalam.Data.Helpers.LrsSettings>(
                configuration.GetSection(Qalam.Data.Helpers.LrsSettings.SectionName));
            services.AddHttpClient<NelcLrsClient>();
            services.AddTransient<ILrsClient>(sp => sp.GetRequiredService<NelcLrsClient>());
            services.AddTransient<IXApiStatementBuilder, XApiStatementBuilder>();
            services.AddTransient<ILrsDispatchService, LrsDispatchService>();

            // Pricing
            services.AddScoped<PackageCatalogService>();
            services.AddScoped<PackageBookingService>();
            services.AddScoped<PackageSubscriptionService>();
            services.AddScoped<PackageSettlementService>();
            services.AddTransient<IPricingEngine, PricingEngine>();
            services.AddTransient<IStudentCoursePriceResolver, StudentCoursePriceResolver>();
            services.AddTransient<IFreeSessionPolicyService, FreeSessionPolicyService>();
            services.AddTransient<IFreeSessionLedgerReadService, FreeSessionLedgerReadService>();
            services.AddTransient<IPricingMarketResolver, PricingMarketResolver>();
            services.AddTransient<IPricingSnapshotWriter, PricingSnapshotWriter>();
            services.AddTransient<ITargetedOpenSessionRequestPricingService, TargetedOpenSessionRequestPricingService>();
            services.AddTransient<IDomainRatePropagationService, DomainRatePropagationService>();
            services.AddTransient<IPricingAdminService, PricingAdminService>();
            services.AddTransient<IPricingMarketService, PricingMarketService>();
            services.AddTransient<ITeacherLevelProgressionService, TeacherLevelProgressionService>();

            return services;
        }
    }
}

