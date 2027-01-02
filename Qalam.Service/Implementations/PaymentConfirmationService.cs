using Qalam.Service.Packages;
using Microsoft.Extensions.Logging;
using Qalam.Data.DTOs.Payment;
using Qalam.Data.Entity.Common.Enums;
using Qalam.Data.Entity.Course;
using Qalam.Data.Entity.Payment;
using Qalam.Data.Entity.Teacher;
using Qalam.Infrastructure.Abstracts;
using Qalam.Service.Abstracts;
using Qalam.Service.Payments;

namespace Qalam.Service.Implementations;

public class PaymentConfirmationService : IPaymentConfirmationService
{
    private readonly IPaymentRepository _paymentRepository;
    private readonly IEnrollmentRepository _enrollmentRepository;
    private readonly IEnrollmentPaymentRepository _enrollmentPaymentRepository;
    private readonly ITeacherAvailabilityRepository _teacherAvailabilityRepository;
    private readonly ICourseScheduleRepository _scheduleRepository;
    private readonly IScheduleGenerationService _scheduleGenerator;
    private readonly IOpenSessionRequestReleaseService _releaseService;
    private readonly IRefundService _refundService;
    private readonly IPaymentGatewayResolver _gatewayResolver;
    private readonly IPaymentTransactionEventService _events;
    private readonly IStudentWalletService _walletService;
    private readonly IPolicyResolver? _policyResolver;
    private readonly ILrsDispatchService _lrsDispatch;
    private readonly ILogger<PaymentConfirmationService> _logger;
    private readonly PackageSettlementService? _packageSettlement;
    private readonly ITeacherRepository? _teacherRepository;
    private readonly INotificationDispatcher? _dispatcher;
    private readonly INotificationCopyFactory? _copy;
    private readonly IGroupCourseFormationService? _formationService;
    private readonly ICourseRepository? _courseRepository;

    public PaymentConfirmationService(
        IPaymentRepository paymentRepository,
        IEnrollmentRepository enrollmentRepository,
        IEnrollmentPaymentRepository enrollmentPaymentRepository,
        ITeacherAvailabilityRepository teacherAvailabilityRepository,
        ICourseScheduleRepository scheduleRepository,
        IScheduleGenerationService scheduleGenerator,
        IOpenSessionRequestReleaseService releaseService,
        IRefundService refundService,
        IPaymentGatewayResolver gatewayResolver,
        IPaymentTransactionEventService events,
        IStudentWalletService walletService,
        ILrsDispatchService lrsDispatch,
        ILogger<PaymentConfirmationService> logger,
        IPolicyResolver? policyResolver = null,
        PackageSettlementService? packageSettlement = null,
        ITeacherRepository? teacherRepository = null,
        INotificationDispatcher? dispatcher = null,
        INotificationCopyFactory? copy = null,
        IGroupCourseFormationService? formationService = null,
        ICourseRepository? courseRepository = null)
    {
        _policyResolver = policyResolver;
        _packageSettlement = packageSettlement;
        _walletService = walletService;
        _paymentRepository = paymentRepository;
        _enrollmentRepository = enrollmentRepository;
        _enrollmentPaymentRepository = enrollmentPaymentRepository;
        _teacherAvailabilityRepository = teacherAvailabilityRepository;
        _scheduleRepository = scheduleRepository;
        _scheduleGenerator = scheduleGenerator;
        _releaseService = releaseService;
        _refundService = refundService;
        _gatewayResolver = gatewayResolver;
        _events = events;
        _lrsDispatch = lrsDispatch;
        _logger = logger;
        _teacherRepository = teacherRepository;
        _dispatcher = dispatcher;
        _copy = copy;
        _formationService = formationService;
        _courseRepository = courseRepository;
    }

    private async Task TryEmitPaymentSuccessAsync(
        Qalam.Data.Entity.Payment.Payment payment,
        Qalam.Data.Entity.Course.Enrollment enrollment,
        CancellationToken cancellationToken)
    {
        if (_dispatcher == null || _copy == null) return;
        try
        {
            var teacherId = enrollment.Course?.TeacherId ?? enrollment.ApprovedByTeacherId;
            var recipients = new List<int>();
            if (enrollment.OwnerUserId.HasValue)
                recipients.Add(enrollment.OwnerUserId.Value);

            if (recipients.Count > 0)
            {
                await _dispatcher.NotifyAsync(
                    recipients,
                    _copy.PaymentSucceededForStudent(enrollment.Id, enrollment.Course?.Title, payment.TotalAmount),
                    cancellationToken);
            }

            if (teacherId > 0 && _teacherRepository != null)
            {
                var teacherUserIds = await _teacherRepository.GetUserIdsByTeacherIdsAsync(
                    new int[] { teacherId }, cancellationToken);
                if (teacherUserIds.TryGetValue(teacherId, out var teacherUserId))
                {
                    await _dispatcher.NotifyAsync(
                        new[] { teacherUserId },
                        _copy.PaymentSucceededForTeacher(enrollment.Id,
                            courseTitle: enrollment.Course?.Title,
                            teacherEarnings: enrollment.PricingSnapshot?.TeacherEarnings ?? 0m),
                        cancellationToken);
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to dispatch payment-succeeded notification for enrollment {EnrollmentId}.", enrollment.Id);
        }
    }

    public async Task<PaymentOwnershipDto?> ResolveLocalPaymentAsync(
        string providerRef,
        CancellationToken cancellationToken = default)
    {
        var payment = await ResolveLocalPaymentEntityAsync(providerRef, cancellationToken);
        if (payment == null)
            return null;

        return new PaymentOwnershipDto
        {
            PaymentId = payment.Id,
            PayerUserId = payment.PayerUserId
        };
    }

    public async Task<PaymentConfirmationOutcome> ConfirmFromGatewayAsync(
        string providerTransactionId,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(providerTransactionId))
            return PaymentConfirmationOutcome.Fail("MISSING_REF", "Provider transaction id is required.");

        var payment = await ResolveLocalPaymentEntityAsync(providerTransactionId, cancellationToken);
        if (payment == null)
            return PaymentConfirmationOutcome.Fail("PAYMENT_NOT_FOUND", "Payment intent not found.");

        if (payment.Status == PaymentStatus.Succeeded)
        {
            var replay = await ConfirmAsync(payment.Id, cancellationToken);
            await RecordConfirmEventAsync(
                payment,
                PaymentTransactionEventType.ConfirmIdempotentReplay,
                replay.Succeeded ? PaymentTransactionEventResult.Success : PaymentTransactionEventResult.Failed,
                PaymentStatus.Succeeded,
                payment.Status,
                providerTransactionId,
                replay.ErrorCode,
                cancellationToken);
            return replay;
        }

        var packageItem = payment.PaymentItems.SingleOrDefault(x => x.ItemType == PaymentItemType.PackageSubscription);
        if (payment.Status == PaymentStatus.Refunded && packageItem != null && payment.FailureMessage == "PACKAGE_UNFULFILLED")
            return PaymentConfirmationOutcome.Fail("PackagePaymentReversed", "The amount was returned to the wallet.");
        if (payment.Status == PaymentStatus.Refunded || (packageItem == null
            && payment.Status is PaymentStatus.Failed or PaymentStatus.Cancelled))
            return PaymentConfirmationOutcome.Fail(
                "PAYMENT_NOT_PAYABLE",
                $"Payment is {payment.Status}.");

        var statusBefore = payment.Status;
        await RecordConfirmEventAsync(
            payment,
            PaymentTransactionEventType.ConfirmRequested,
            PaymentTransactionEventResult.Pending,
            statusBefore,
            null,
            providerTransactionId,
            null,
            cancellationToken);

        IPaymentGateway gateway;
        try
        {
            gateway = _gatewayResolver.Resolve(payment.PaymentProvider);
        }
        catch (InvalidOperationException ex)
        {
            return PaymentConfirmationOutcome.Fail("UNKNOWN_PROVIDER", ex.Message);
        }

        // Prefer the stored ref (invoice id for Moyasar hosted) so Fetch can load nested payments.
        // Also try the client-supplied ref (often the Moyasar payment id from return URL).
        var fetchRef = payment.ProviderTransactionId ?? providerTransactionId;
        var remote = await gateway.FetchAsync(fetchRef, cancellationToken);
        if (remote == null && !string.Equals(fetchRef, providerTransactionId, StringComparison.Ordinal))
            remote = await gateway.FetchAsync(providerTransactionId, cancellationToken);

        if (remote == null)
        {
            await RecordConfirmEventAsync(
                payment,
                PaymentTransactionEventType.ConfirmFailed,
                PaymentTransactionEventResult.NotFound,
                statusBefore,
                payment.Status,
                providerTransactionId,
                "PROVIDER_NOT_FOUND",
                cancellationToken);
            return PaymentConfirmationOutcome.Fail("PROVIDER_NOT_FOUND", "Provider payment not found.");
        }

        await RecordConfirmEventAsync(
            payment,
            PaymentTransactionEventType.ConfirmRemoteVerified,
            PaymentTransactionEventResult.Success,
            statusBefore,
            payment.Status,
            providerTransactionId,
            remote.Status,
            cancellationToken);

        if (remote.MappedStatus != PaymentStatus.Succeeded
            && !MoyasarStatusMapper.IsPaid(remote.Status))
        {
            if (packageItem == null && remote.MappedStatus == PaymentStatus.Failed)
            {
                payment.Status = PaymentStatus.Failed;
                payment.FailureMessage = Truncate(remote.Message, 500);
                payment.UpdatedAt = DateTime.UtcNow;
                await _paymentRepository.UpdateAsync(payment);
            }

            await RecordConfirmEventAsync(
                payment,
                PaymentTransactionEventType.ConfirmFailed,
                PaymentTransactionEventResult.Failed,
                statusBefore,
                payment.Status,
                providerTransactionId,
                remote.Message ?? remote.Status,
                cancellationToken);

            return PaymentConfirmationOutcome.Fail(
                "NOT_PAID",
                remote.Message ?? $"Payment status is '{remote.Status}'.");
        }

        var expectedHalalas = MinorUnitConverter.ToHalalas(payment.TotalAmount);
        // Mock gateway returns AmountHalalas = 0; skip amount check for Mock.
        var isMock = gateway.ProviderName.Equals(MockPaymentGateway.Name, StringComparison.OrdinalIgnoreCase);
        if (!isMock
            && (remote.AmountHalalas != expectedHalalas
                || !string.Equals(remote.Currency, payment.Currency, StringComparison.OrdinalIgnoreCase)))
        {
            await RecordConfirmEventAsync(
                payment,
                PaymentTransactionEventType.ConfirmAmountMismatch,
                PaymentTransactionEventResult.Mismatch,
                statusBefore,
                payment.Status,
                providerTransactionId,
                "PAYMENT_AMOUNT_MISMATCH",
                cancellationToken);
            return PaymentConfirmationOutcome.Fail("PAYMENT_AMOUNT_MISMATCH", "PAYMENT_AMOUNT_MISMATCH");
        }

        PaymentConfirmationOutcome outcome;
        if (packageItem != null)
        {
            outcome = await _packageSettlement!.ConfirmAsync(payment, packageItem.ReferenceId, cancellationToken,
                verified => ApplyVerifiedPayment(verified, remote));
        }
        else
        {
            ApplyVerifiedPayment(payment, remote);
            await _paymentRepository.UpdateAsync(payment);
            outcome = await ConfirmAsync(payment.Id, cancellationToken);
        }
        await RecordConfirmEventAsync(
            payment,
            outcome.Succeeded
                ? PaymentTransactionEventType.ConfirmSucceeded
                : PaymentTransactionEventType.ConfirmFailed,
            outcome.Succeeded
                ? PaymentTransactionEventResult.Success
                : PaymentTransactionEventResult.Failed,
            statusBefore,
            payment.Status,
            providerTransactionId,
            outcome.ErrorCode,
            cancellationToken);

        if (outcome.Succeeded)
        {
            await RecordConfirmEventAsync(
                payment,
                PaymentTransactionEventType.EnrollmentActivated,
                PaymentTransactionEventResult.Success,
                statusBefore,
                payment.Status,
                providerTransactionId,
                null,
                cancellationToken);
        }
        else if (outcome.ErrorCode is "SCHEDULE_CONFLICT_RELEASED" or "SCHEDULE_CONFLICT_REFUNDED")
        {
            await RecordConfirmEventAsync(
                payment,
                PaymentTransactionEventType.ScheduleConflict,
                PaymentTransactionEventResult.Failed,
                statusBefore,
                payment.Status,
                providerTransactionId,
                outcome.ErrorCode,
                cancellationToken);
        }

        return outcome;
    }

    private static void ApplyVerifiedPayment(Payment payment, GatewayPaymentDto remote)
    {
        // Retain invoice id before promoting ProviderTransactionId to the real payment id.
        if (!string.IsNullOrWhiteSpace(remote.InvoiceId)
            && string.IsNullOrWhiteSpace(payment.ProviderInvoiceId))
        {
            payment.ProviderInvoiceId = remote.InvoiceId;
        }
        else if (string.IsNullOrWhiteSpace(payment.ProviderInvoiceId)
                 && !string.IsNullOrWhiteSpace(payment.ProviderTransactionId)
                 && !string.IsNullOrWhiteSpace(remote.Id)
                 && !remote.Id.Equals(payment.ProviderTransactionId, StringComparison.OrdinalIgnoreCase)
                 && (string.IsNullOrWhiteSpace(remote.InvoiceId)
                     || payment.ProviderTransactionId.Equals(remote.InvoiceId, StringComparison.OrdinalIgnoreCase)))
        {
            // Current stored ref is the invoice; keep it when promoting to payment id.
            payment.ProviderInvoiceId = payment.ProviderTransactionId;
        }

        // Promote invoice id → real payment id so refunds hit /payments/{id}.
        // Hosted Fetch(invoice) maps nested paid payment → remote.Id is the payment id.
        if (!string.IsNullOrWhiteSpace(remote.Id)
            && !remote.Id.Equals(payment.ProviderTransactionId, StringComparison.OrdinalIgnoreCase)
            && (string.IsNullOrWhiteSpace(remote.InvoiceId)
                || !remote.Id.Equals(remote.InvoiceId, StringComparison.OrdinalIgnoreCase)))
        {
            payment.ProviderTransactionId = remote.Id;
        }

        payment.Status = PaymentStatus.Succeeded;
        if (remote.FeeHalalas.HasValue)
            payment.ProviderFee = MinorUnitConverter.FromHalalas(remote.FeeHalalas.Value);
        payment.UpdatedAt = DateTime.UtcNow;
    }

    private async Task RecordConfirmEventAsync(
        Data.Entity.Payment.Payment payment,
        PaymentTransactionEventType eventType,
        PaymentTransactionEventResult result,
        PaymentStatus? statusBefore,
        PaymentStatus? statusAfter,
        string? providerRef,
        string? notes,
        CancellationToken cancellationToken)
    {
        var req = new PaymentTransactionEventRequest
        {
            PaymentId = payment.Id,
            PaymentProvider = payment.PaymentProvider,
            Source = PaymentTransactionEventSource.ClientConfirm,
            EventType = eventType,
            Result = result,
            StatusBefore = statusBefore,
            StatusAfter = statusAfter,
            Amount = payment.TotalAmount,
            Currency = payment.Currency,
            ProviderPaymentId = payment.ProviderTransactionId ?? providerRef,
            ProviderInvoiceId = payment.ProviderInvoiceId,
            Notes = notes,
            ErrorMessage = result is PaymentTransactionEventResult.Failed
                or PaymentTransactionEventResult.Mismatch
                or PaymentTransactionEventResult.NotFound
                ? notes
                : null
        };
        await _events.EnrichLinksFromPaymentAsync(req, payment, cancellationToken);
        await _events.RecordAsync(req, cancellationToken);
    }

    /// <summary>
    /// Bidirectional Moyasar hosted resolve:
    /// - client sends payment id, DB has invoice id → Fetch payment → InvoiceId → local row
    /// - client sends invoice id, DB already promoted to payment id → Fetch invoice → nested payment Id → local row
    /// </summary>
    private async Task<Data.Entity.Payment.Payment?> ResolveLocalPaymentEntityAsync(
        string providerRef,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(providerRef))
            return null;

        var direct = await _paymentRepository.GetByProviderTransactionIdAsync(
            providerRef, cancellationToken);
        if (direct != null)
            return direct;

        foreach (var gateway in _gatewayResolver.All)
        {
            try
            {
                var remote = await gateway.FetchAsync(providerRef, cancellationToken);
                if (remote == null)
                    continue;

                // Payment id → invoice id still stored on Pending row.
                if (!string.IsNullOrWhiteSpace(remote.InvoiceId))
                {
                    var byInvoice = await _paymentRepository.GetByProviderTransactionIdAsync(
                        remote.InvoiceId, cancellationToken);
                    if (byInvoice != null)
                        return byInvoice;
                }

                // Invoice fetch mapped to nested payment: DB may already hold payment id (post-promote).
                if (!string.IsNullOrWhiteSpace(remote.Id)
                    && !remote.Id.Equals(providerRef, StringComparison.OrdinalIgnoreCase))
                {
                    var byPayment = await _paymentRepository.GetByProviderTransactionIdAsync(
                        remote.Id, cancellationToken);
                    if (byPayment != null)
                        return byPayment;
                }
            }
            catch (Exception ex)
            {
                _logger.LogDebug(ex, "Payment resolve via {Provider} failed", gateway.ProviderName);
            }
        }

        return null;
    }

    private static string? Truncate(string? s, int max)
        => string.IsNullOrEmpty(s) ? s : (s.Length <= max ? s : s[..max]);

    private async Task<PaymentConfirmationOutcome> ConfirmWalletTopUpAsync(
        Data.Entity.Payment.Payment payment,
        CancellationToken cancellationToken)
    {
        if (payment.Status != PaymentStatus.Succeeded)
            return PaymentConfirmationOutcome.Fail("PAYMENT_NOT_PAID", "Payment has not been marked paid yet.");

        var credit = await _walletService.CreditAsync(new WalletEntryRequest
        {
            UserId = payment.PayerUserId,
            Amount = payment.TotalAmount,
            Type = WalletTransactionType.TopUp,
            PaymentId = payment.Id,
            Description = "Wallet top-up",
            ReasonCode = "TOPUP"
        }, cancellationToken);

        if (!credit.Succeeded)
            return PaymentConfirmationOutcome.Fail(credit.ErrorCode ?? "WALLET_CREDIT_FAILED", "Wallet credit failed.");

        if (_dispatcher != null && _copy != null)
        {
            try
            {
                await _dispatcher.NotifyAsync(
                    new[] { payment.PayerUserId },
                    _copy.WalletToppedUp(payment.TotalAmount),
                    cancellationToken);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Failed to dispatch wallet-topped-up notification for payment {PaymentId}.", payment.Id);
            }
        }

        return PaymentConfirmationOutcome.Ok(new PaymentResultDto
        {
            PaymentId = payment.Id,
            Status = payment.Status,
            TotalAmount = payment.TotalAmount,
            Currency = payment.Currency,
            PaidAt = credit.Transaction!.CreatedAt,
            EnrollmentActivated = false,
            SchedulesCreated = 0
        });
    }

    public async Task<PaymentConfirmationOutcome> ConfirmAsync(
        int paymentId,
        CancellationToken cancellationToken = default)
    {
        var payment = await _paymentRepository.GetByIdWithItemsAsync(paymentId, cancellationToken);
        if (payment == null)
            return PaymentConfirmationOutcome.Fail("PAYMENT_NOT_FOUND", "Payment not found.");

        if (payment.Status is PaymentStatus.Failed or PaymentStatus.Cancelled)
            return PaymentConfirmationOutcome.Fail("PAYMENT_NOT_PAYABLE", $"Payment is {payment.Status}.");

        if (payment.Status == PaymentStatus.Refunded)
            return PaymentConfirmationOutcome.Fail("PAYMENT_REFUNDED", "Payment was already refunded.");

        if (payment.PaymentItems.Any(i => i.ItemType == PaymentItemType.WalletTopUp))
            return await ConfirmWalletTopUpAsync(payment, cancellationToken);

        var package = payment.PaymentItems.SingleOrDefault(i => i.ItemType == PaymentItemType.PackageSubscription);
        if (package != null)
            return await _packageSettlement!.ConfirmAsync(payment, package.ReferenceId, cancellationToken);

        var enrollmentId = payment.PaymentItems
            .FirstOrDefault(i => i.ItemType == PaymentItemType.CourseEnrollment)
            ?.ReferenceId;
        if (enrollmentId is null or <= 0)
            return PaymentConfirmationOutcome.Fail("PAYMENT_NO_ENROLLMENT", "Payment is not linked to an enrollment.");

        var enrollment = await _enrollmentRepository.GetByIdForPaymentAsync(enrollmentId.Value, cancellationToken);
        if (enrollment == null)
            return PaymentConfirmationOutcome.Fail("ENROLLMENT_NOT_FOUND", "Enrollment not found.");

        // Idempotent: already activated.
        if (payment.Status == PaymentStatus.Succeeded
            && enrollment.EnrollmentStatus == EnrollmentStatus.Active
            && enrollment.CourseSchedules.Count > 0)
        {
            return PaymentConfirmationOutcome.Ok(new PaymentResultDto
            {
                PaymentId = payment.Id,
                Status = payment.Status,
                TotalAmount = payment.TotalAmount,
                Currency = payment.Currency,
                PaidAt = enrollment.ActivatedAt ?? payment.UpdatedAt ?? payment.CreatedAt,
                EnrollmentActivated = true,
                SchedulesCreated = enrollment.CourseSchedules.Count
            });
        }

        if (payment.Status != PaymentStatus.Succeeded
            && payment.Status != PaymentStatus.Pending)
        {
            return PaymentConfirmationOutcome.Fail(
                "PAYMENT_INVALID_STATUS",
                $"Cannot confirm payment in status {payment.Status}.");
        }

        // Caller (confirm command / webhook) must mark Succeeded before ConfirmAsync for card pays.
        // Mock path creates Succeeded then calls ConfirmAsync. Pending + free (0) is also allowed.
        if (payment.Status == PaymentStatus.Pending && payment.TotalAmount > 0)
            return PaymentConfirmationOutcome.Fail(
                "PAYMENT_NOT_PAID",
                "Payment has not been marked paid yet.");

        if (payment.Status == PaymentStatus.Pending && payment.TotalAmount == 0)
            payment.Status = PaymentStatus.Succeeded;

        var now = DateTime.UtcNow;
        var transaction = await _paymentRepository.BeginTransactionAsync();
        try
        {
            await _enrollmentRepository.AcquirePaymentConfirmationLockAsync(enrollment.Id, cancellationToken);

            // A concurrent confirm may have activated the enrollment while we waited for the lock;
            // the tracked graph is stale, so check the database before generating schedules again.
            var (committedStatus, committedSchedules) = await _enrollmentRepository
                .GetCommittedActivationStateAsync(enrollment.Id, cancellationToken);
            if (committedStatus == EnrollmentStatus.Active && committedSchedules > 0)
            {
                await _paymentRepository.SaveChangesAsync();
                await _paymentRepository.CommitAsync();
                return PaymentConfirmationOutcome.Ok(new PaymentResultDto
                {
                    PaymentId = payment.Id,
                    Status = payment.Status,
                    TotalAmount = payment.TotalAmount,
                    Currency = payment.Currency,
                    PaidAt = enrollment.ActivatedAt ?? payment.UpdatedAt ?? now,
                    EnrollmentActivated = true,
                    SchedulesCreated = committedSchedules
                });
            }

            var pendingParticipants = enrollment.Participants
                .Where(p => p.PaymentStatus == PaymentStatus.Pending)
                .ToList();

            foreach (var p in pendingParticipants)
            {
                if (payment.EnrollmentPayments.All(ep => ep.EnrollmentParticipantId != p.Id))
                {
                    await _enrollmentPaymentRepository.AddAsync(new EnrollmentPayment
                    {
                        EnrollmentParticipantId = p.Id,
                        PaymentId = payment.Id,
                        Status = PaymentStatus.Succeeded
                    });
                }

                p.PaymentStatus = PaymentStatus.Succeeded;
                p.PaidAt = now;
            }

            foreach (var ep in payment.EnrollmentPayments)
                ep.Status = PaymentStatus.Succeeded;

            enrollment.PaidByUserId = payment.PayerUserId;
            enrollment.AmountDue = payment.TotalAmount;

            var isSessionRequest = enrollment.Source == EnrollmentSource.SessionRequest
                || enrollment.CourseId == null;

            if (enrollment.EnrollmentStatus != EnrollmentStatus.Active)
            {
                enrollment.EnrollmentStatus = EnrollmentStatus.Active;
                enrollment.ActivatedAt = now;
            }
            if (_policyResolver != null)
                await _policyResolver.SnapshotAsync(enrollment, cancellationToken);

            // ─── Open Group: schedules come from the fixed cohort sessions, not slot selection. ───
            if (enrollment.Kind == EnrollmentKind.OpenGroup && enrollment.CourseId.HasValue)
            {
                if (enrollment.CourseSchedules.Count == 0 && committedSchedules == 0 && _courseRepository != null)
                {
                    var cohort = await _courseRepository.GetGroupSessionsAsync(enrollment.CourseId.Value, cancellationToken);
                    foreach (var gs in cohort)
                    {
                        enrollment.CourseSchedules.Add(new CourseSchedule
                        {
                            CourseGroupSessionId = gs.Id,
                            CourseSessionId = gs.CourseSessionId,
                            Date = gs.Date,
                            TeacherAvailabilityId = null,
                            DurationMinutes = gs.DurationMinutes,
                            TeachingModeId = gs.TeachingModeId,
                            LocationId = gs.LocationId,
                            Status = ScheduleStatus.Scheduled
                        });
                    }
                }

                var openGroupSchedules = enrollment.CourseSchedules.Count > 0
                    ? enrollment.CourseSchedules.Count
                    : committedSchedules;

                payment.Status = PaymentStatus.Succeeded;
                payment.UpdatedAt = now;
                await _paymentRepository.SaveChangesAsync();
                await _paymentRepository.CommitAsync();

                try
                {
                    await _lrsDispatch.DispatchEnrollmentActivatedAsync(enrollment, cancellationToken);
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex,
                        "Failed to dispatch LRS enrollment-activated for open group Enrollment {EnrollmentId}", enrollment.Id);
                }

                await TryEmitPaymentSuccessAsync(payment, enrollment, cancellationToken);

                if (_formationService != null)
                {
                    try
                    {
                        await _formationService.TryConfirmAsync(enrollment.CourseId.Value, cancellationToken);
                    }
                    catch (Exception ex)
                    {
                        _logger.LogWarning(ex,
                            "Cohort confirmation check failed for course {CourseId} after payment.", enrollment.CourseId);
                    }
                }

                return PaymentConfirmationOutcome.Ok(new PaymentResultDto
                {
                    PaymentId = payment.Id,
                    Status = payment.Status,
                    TotalAmount = payment.TotalAmount,
                    Currency = payment.Currency,
                    PaidAt = now,
                    EnrollmentActivated = true,
                    SchedulesCreated = openGroupSchedules
                });
            }

            var today = DateOnly.FromDateTime(now);
            var enrollmentRequest = enrollment.EnrollmentRequest;
            DateOnly preferredStart;
            DateOnly preferredEnd;
            List<(DateOnly Date, int TeacherAvailabilityId)> selections;
            Dictionary<int, TeacherAvailability> availabilityById;

            if (enrollmentRequest != null
                && enrollmentRequest.SelectedSessionSlots != null
                && enrollmentRequest.SelectedSessionSlots.Count > 0)
            {
                preferredStart = enrollmentRequest.PreferredStartDate;
                preferredEnd = enrollmentRequest.PreferredEndDate;
                var ordered = enrollmentRequest.SelectedSessionSlots.OrderBy(s => s.SessionNumber).ToList();
                selections = ordered.Select(s => (s.SessionDate, s.TeacherAvailabilityId)).ToList();
                availabilityById = new Dictionary<int, TeacherAvailability>();
                foreach (var row in ordered)
                {
                    if (row.TeacherAvailability != null)
                        availabilityById[row.TeacherAvailabilityId] = row.TeacherAvailability;
                }
                foreach (var sa in enrollmentRequest.SelectedAvailabilities)
                {
                    if (sa.TeacherAvailability != null)
                        availabilityById[sa.TeacherAvailability.Id] = sa.TeacherAvailability;
                }
            }
            else
            {
                preferredStart = enrollment.PreferredStartDate ?? today;
                preferredEnd = enrollment.PreferredEndDate ?? preferredStart.AddYears(2);
                var ordered = enrollment.SelectedSessionSlots.OrderBy(s => s.SessionNumber).ToList();
                selections = ordered.Select(s => (s.SessionDate, s.TeacherAvailabilityId)).ToList();
                availabilityById = new Dictionary<int, TeacherAvailability>();
                foreach (var row in ordered)
                {
                    if (row.TeacherAvailability != null)
                        availabilityById[row.TeacherAvailabilityId] = row.TeacherAvailability;
                }
            }

            var effectiveStart = preferredStart < today ? today : preferredStart;
            var teacherId = isSessionRequest
                ? enrollment.ApprovedByTeacherId
                : enrollment.Course!.TeacherId;

            await _scheduleRepository.AcquireTeacherBookingLockAsync(teacherId, cancellationToken);
            var blockedExceptions = await _teacherAvailabilityRepository.GetTeacherExceptionsAsync(
                teacherId,
                effectiveStart,
                preferredEnd);

            var existingScheduledSlots = await _scheduleRepository.GetScheduledSlotsAsync(
                effectiveStart,
                preferredEnd,
                availabilityById.Keys.ToList(),
                cancellationToken);

            ScheduleGenerationResult preview;
            int teachingModeId;
            Dictionary<int, int>? courseSessionIdByNumber = null;

            if (isSessionRequest)
            {
                if (selections.Count == 0)
                {
                    await _paymentRepository.RollBackAsync();
                    return PaymentConfirmationOutcome.Fail(
                        "NO_SLOTS",
                        "Enrollment has no selected session slots to schedule.");
                }

                teachingModeId = enrollment.OpenSessionRequest?.TeachingModeId
                    ?? throw new InvalidOperationException("Session request enrollment missing OpenSessionRequest.");

                var durationBySession = enrollment.OpenSessionRequest!.Sessions
                    .ToDictionary(s => s.SequenceNumber, s => s.DurationMinutes);

                var proposed = selections
                    .Select((sel, idx) =>
                    {
                        var sessionNumber = enrollment.SelectedSessionSlots
                            .OrderBy(s => s.SessionNumber)
                            .ElementAt(idx).SessionNumber;
                        var duration = durationBySession.TryGetValue(sessionNumber, out var d)
                            ? d
                            : (availabilityById.TryGetValue(sel.TeacherAvailabilityId, out var ta)
                               && ta.TimeSlot != null
                                ? ta.TimeSlot.ResolveDurationMinutes()
                                : 60);
                        return new CourseRequestProposedSession
                        {
                            SessionNumber = sessionNumber,
                            DurationMinutes = duration
                        };
                    })
                    .ToList();

                var stubCourse = new Course { IsFlexible = true, TeachingModeId = teachingModeId };
                var stubRequest = new CourseEnrollmentRequest { ProposedSessions = proposed };

                preview = _scheduleGenerator.PreviewExplicit(
                    stubCourse,
                    stubRequest,
                    selections,
                    availabilityById,
                    blockedExceptions,
                    existingScheduledSlots,
                    preferredEnd);
            }
            else
            {
                teachingModeId = enrollment.Course!.TeachingModeId;
                var stubOrRequest = enrollmentRequest ?? new CourseEnrollmentRequest { ProposedSessions = [] };

                if (selections.Count > 0)
                {
                    preview = _scheduleGenerator.PreviewExplicit(
                        enrollment.Course!,
                        stubOrRequest,
                        selections,
                        availabilityById,
                        blockedExceptions,
                        existingScheduledSlots,
                        preferredEnd);
                }
                else if (enrollmentRequest != null)
                {
                    var slots = enrollmentRequest.SelectedAvailabilities
                        .Select(sa => sa.TeacherAvailability)
                        .Where(ta => ta != null)
                        .ToList();

                    var existingForAvail = await _scheduleRepository.GetScheduledSlotsAsync(
                        effectiveStart,
                        preferredEnd,
                        slots.Select(s => s!.Id).ToList(),
                        cancellationToken);

                    preview = _scheduleGenerator.Preview(
                        enrollment.Course!,
                        enrollmentRequest,
                        slots!,
                        blockedExceptions,
                        existingForAvail,
                        effectiveStart,
                        preferredEnd);
                }
                else
                {
                    await _paymentRepository.RollBackAsync();
                    return PaymentConfirmationOutcome.Fail(
                        "NO_SLOTS",
                        "Enrollment has no selected session slots to schedule.");
                }

                if (!enrollment.Course!.IsFlexible && enrollment.Course.Sessions != null)
                {
                    courseSessionIdByNumber = enrollment.Course.Sessions
                        .GroupBy(cs => cs.SessionNumber)
                        .ToDictionary(g => g.Key, g => g.First().Id);
                }
            }

            if (preview.Conflicts.Count > 0)
            {
                await _paymentRepository.RollBackAsync();

                // Money already captured — refund and release OSR.
                if (payment.TotalAmount > 0 && payment.Status == PaymentStatus.Succeeded)
                {
                    try
                    {
                        await _refundService.IssueRefundAsync(
                            payment.Id,
                            enrollment.Id,
                            payment.TotalAmount,
                            payment.Currency,
                            "SCHEDULE_CONFLICT_AUTO_REFUND",
                            initiatedByUserId: null,
                            cancellationToken);
                    }
                    catch (Exception ex)
                    {
                        _logger.LogError(
                            ex,
                            "Auto-refund failed after schedule conflict for payment {PaymentId}",
                            payment.Id);
                    }
                }

                if (isSessionRequest && enrollment.Id > 0)
                {
                    await _releaseService.ReleaseAfterPaymentConflictAsync(
                        enrollment.Id, cancellationToken);
                }

                return PaymentConfirmationOutcome.Fail(
                    payment.TotalAmount > 0
                        ? "SCHEDULE_CONFLICT_REFUNDED"
                        : "SCHEDULE_CONFLICT_RELEASED",
                    payment.TotalAmount > 0
                        ? "Schedule conflict after payment — refund issued."
                        : "SCHEDULE_CONFLICT_RELEASED");
            }

            if (!preview.FitsInWindow)
            {
                await _paymentRepository.RollBackAsync();
                return PaymentConfirmationOutcome.Fail(
                    "SCHEDULE_WINDOW",
                    $"Schedule no longer fits before {preferredEnd:yyyy-MM-dd}. Please re-submit with a longer window.");
            }

            // Avoid duplicating schedules on retry.
            if (enrollment.CourseSchedules.Count == 0 && committedSchedules == 0)
            {
                foreach (var s in preview.Slots)
                {
                    int? courseSessionId = null;
                    if (courseSessionIdByNumber != null
                        && courseSessionIdByNumber.TryGetValue(s.SessionNumber, out var sid))
                    {
                        courseSessionId = sid;
                    }

                    enrollment.CourseSchedules.Add(new CourseSchedule
                    {
                        Date = s.Date,
                        TeacherAvailabilityId = s.TeacherAvailabilityId,
                        DurationMinutes = s.DurationMinutes,
                        TeachingModeId = teachingModeId,
                        CourseSessionId = courseSessionId,
                        LocationId = null,
                        Status = ScheduleStatus.Scheduled
                    });
                }
            }

            var schedulesCreated = enrollment.CourseSchedules.Count > 0
                ? enrollment.CourseSchedules.Count
                : preview.Slots.Count;

            if (isSessionRequest && enrollment.OpenSessionRequest != null)
            {
                enrollment.OpenSessionRequest.Status = OpenSessionRequestStatus.Paid;
                enrollment.OpenSessionRequest.UpdatedAt = now;
            }

            payment.Status = PaymentStatus.Succeeded;
            payment.UpdatedAt = now;

            await _paymentRepository.SaveChangesAsync();
            await _paymentRepository.CommitAsync();

            try
            {
                await _lrsDispatch.DispatchEnrollmentActivatedAsync(enrollment, cancellationToken);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex,
                    "Failed to dispatch LRS enrollment-activated for Enrollment {EnrollmentId}",
                    enrollment.Id);
            }

            await TryEmitPaymentSuccessAsync(payment, enrollment, cancellationToken);

            return PaymentConfirmationOutcome.Ok(new PaymentResultDto
            {
                PaymentId = payment.Id,
                Status = payment.Status,
                TotalAmount = payment.TotalAmount,
                Currency = payment.Currency,
                PaidAt = now,
                EnrollmentActivated = true,
                SchedulesCreated = schedulesCreated
            });
        }
        catch
        {
            await _paymentRepository.RollBackAsync();
            throw;
        }
    }
}
