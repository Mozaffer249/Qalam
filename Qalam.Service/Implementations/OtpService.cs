using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Qalam.Data.Entity.Common.Enums;
using Qalam.Data.Entity.Identity;
using Qalam.Infrastructure.Abstracts;
using Qalam.Service.Abstracts;
using Qalam.Service.Email;
using Qalam.Service.Models;

namespace Qalam.Service.Implementations;

public class OtpService : IOtpService
{
    public const string TestOtpCode = IOtpService.TestOtpCode;

    private readonly IPhoneOtpRepository _phoneOtpRepository;
    private readonly ILoginOtpRepository _loginOtpRepository;
    private readonly IReviewerAccountRepository _reviewerAccountRepository;
    private readonly IEmailService _emailService;
    private readonly ISmsService _smsService;
    private readonly IAuthLoginOtpHelper _authLoginOtpHelper;
    private readonly IHostEnvironment _hostEnvironment;
    private readonly ILogger<OtpService> _logger;

    public OtpService(
        IPhoneOtpRepository phoneOtpRepository,
        ILoginOtpRepository loginOtpRepository,
        IReviewerAccountRepository reviewerAccountRepository,
        IEmailService emailService,
        ISmsService smsService,
        IAuthLoginOtpHelper authLoginOtpHelper,
        IHostEnvironment hostEnvironment,
        ILogger<OtpService> logger)
    {
        _phoneOtpRepository = phoneOtpRepository;
        _loginOtpRepository = loginOtpRepository;
        _reviewerAccountRepository = reviewerAccountRepository;
        _emailService = emailService;
        _smsService = smsService;
        _authLoginOtpHelper = authLoginOtpHelper;
        _hostEnvironment = hostEnvironment;
        _logger = logger;
    }

    public async Task<string?> GeneratePhoneOtpAsync(string countryCode, string phoneNumber)
    {
        var hasValidOtp = await _phoneOtpRepository.HasValidOtpAsync(phoneNumber);
        if (hasValidOtp)
        {
            _logger.LogWarning("Valid OTP already exists for phone {Phone}", phoneNumber);
            return null;
        }

        await _phoneOtpRepository.RemoveExpiredOtpsAsync(phoneNumber);
        await _phoneOtpRepository.SaveChangesAsync();

        var otpCode = GenerateCode(4);
        var otp = new PhoneConfirmationOtp
        {
            CountryCode = countryCode,
            PhoneNumber = phoneNumber,
            OtpCode = otpCode,
            CreatedAt = DateTime.UtcNow,
            ExpiresAt = DateTime.UtcNow.AddSeconds(30),
            IsUsed = false
        };

        await _phoneOtpRepository.AddAsync(otp);
        _logger.LogInformation("Legacy phone OTP generated for {Phone}", phoneNumber);
        return otpCode;
    }

    public async Task<bool> VerifyPhoneOtpAsync(string phoneNumber, string otpCode)
    {
        if (IsTestCodeAllowed(otpCode))
        {
            _logger.LogInformation("Test OTP used for phone {Phone}", phoneNumber);
            return true;
        }

        var otp = await _phoneOtpRepository.GetValidOtpAsync(phoneNumber, otpCode);
        if (otp == null)
        {
            _logger.LogWarning("Invalid or expired legacy OTP for phone {Phone}", phoneNumber);
            return false;
        }

        return true;
    }

    public async Task SendOtpSmsAsync(string fullPhoneNumber, string otpCode)
    {
        _logger.LogInformation("SMS OTP to {Phone}: {OTP}", fullPhoneNumber, otpCode);
        try
        {
            await _smsService.SendSmsAsync(fullPhoneNumber, $"Your Qalam verification code is: {otpCode}");
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "SMS send failed for {Phone}; OTP logged only", fullPhoneNumber);
        }
    }

    public async Task<LoginOtpSendResult?> GenerateAndSendLoginOtpAsync(
        LoginOtpSendOptions options,
        CancellationToken cancellationToken = default)
    {
        var phone = options.PhoneNumber;
        // Resend throttle: decoupled from OTP expiry so the code stays valid for ExpirySeconds
        // (e.g. 5 min) while the user can ask for a new one every ResendCooldownSeconds
        // (default 45 s). HasValidOtpAsync conflated the two and locked users out for the full
        // expiry window.
        if (await _loginOtpRepository.HasRecentOtpAsync(phone, options.OtpSettings.ResendCooldownSeconds, cancellationToken))
        {
            _logger.LogWarning(
                "OTP resend throttled for phone {Phone}: a code was issued within the last {Cooldown}s.",
                phone, options.OtpSettings.ResendCooldownSeconds);
            return null;
        }

        await _loginOtpRepository.RemoveExpiredOtpsAsync(phone, cancellationToken);

        var useEmail = string.Equals(options.PersonaSettings.OtpDelivery, "Email", StringComparison.OrdinalIgnoreCase);
        var deliveryEmail = _authLoginOtpHelper.ResolveDeliveryEmail(new LoginOtpEmailContext
        {
            Settings = options.PersonaSettings,
            IsNewUser = options.IsNewUser,
            RequestEmail = options.RequestEmail,
            ExistingUserEmail = options.ExistingUserEmail
        });

        if (useEmail && string.IsNullOrEmpty(deliveryEmail))
            throw new InvalidOperationException("Email is required to send OTP.");

        var channel = useEmail ? LoginOtpChannel.Email : LoginOtpChannel.Sms;
        var fullPhone = $"{options.CountryCode}{phone}";
        var deliveryDestination = useEmail ? deliveryEmail! : fullPhone;
        var otpCode = GenerateCode(options.OtpSettings.Length);
        var expiresAt = DateTime.UtcNow.AddSeconds(options.OtpSettings.ExpirySeconds);

        var loginOtp = new LoginOtp
        {
            Channel = channel,
            PhoneNumber = phone,
            CountryCode = options.CountryCode,
            PendingEmail = deliveryEmail ?? (string.IsNullOrWhiteSpace(options.RequestEmail) ? null : options.RequestEmail.Trim()),
            DeliveryDestination = deliveryDestination,
            OtpCode = otpCode,
            CreatedAt = DateTime.UtcNow,
            ExpiresAt = expiresAt,
            IsUsed = false
        };

        await _loginOtpRepository.AddAsync(loginOtp, cancellationToken);

        var skipForReviewer = await _reviewerAccountRepository
            .GetActiveByPhoneAsync(fullPhone, cancellationToken) is not null;

        if (ShouldSkipOtpDelivery() || skipForReviewer)
        {
            // Staging/Dev: do not hit SMTP/SMS — use AllowTestCode (1234) or the logged code.
            // Reviewer accounts (any env): skip real delivery so app-store reviewers never bounce
            // a real SMS/email and use the fixed test code instead.
            _logger.LogWarning(
                "OTP delivery skipped ({Env}, reviewer={Reviewer}): {Persona} OTP for phone {Phone} → {Destination} code={Code}. " +
                "Use test code {TestCode} when AllowTestCode is enabled or the user is a reviewer account.",
                _hostEnvironment.EnvironmentName,
                skipForReviewer,
                options.Persona,
                phone,
                deliveryDestination,
                otpCode,
                TestOtpCode);
        }
        else if (channel == LoginOtpChannel.Email)
        {
            var expiryMinutes = Math.Max(1, options.OtpSettings.ExpirySeconds / 60);
            var subject = LoginOtpEmailTemplate.BuildSubject(options.Persona);
            var body = LoginOtpEmailTemplate.BuildHtmlBody(otpCode, expiryMinutes, options.Persona);
            try
            {
                await _emailService.SendEmailAsync(deliveryEmail!, subject, body, EmailKind.Otp);
                // With the default Queued strategy this only confirms the message landed on the
                // RabbitMQ email-queue — actual SMTP delivery happens later in the
                // MessagingApi.EmailConsumerService. With the Direct strategy this confirms SMTP success.
                _logger.LogInformation(
                    "Login OTP dispatched for {Persona} via {Strategy} to {Email} (phone {Phone}). " +
                    "If queued, verify the MessagingApi consumer log line 'email consumed and sent to: {Email}' to confirm delivery.",
                    options.Persona, "configured-strategy", deliveryEmail, phone, deliveryEmail);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex,
                    "Failed to dispatch Login OTP for {Persona} to {Email} (phone {Phone}). Email NOT sent.",
                    options.Persona, deliveryEmail, phone);
                throw;
            }
        }
        else
        {
            await SendOtpSmsAsync(fullPhone, otpCode);
        }

        return new LoginOtpSendResult
        {
            Channel = channel,
            OtpSentTo = channel == LoginOtpChannel.Email ? "email" : "sms",
            // Show full email so the user can confirm the destination; keep phone masked.
            MaskedDestination = channel == LoginOtpChannel.Email
                ? deliveryEmail!
                : _authLoginOtpHelper.MaskPhone(phone)
        };
    }

    public async Task<bool> VerifyLoginOtpAsync(
        string phoneNumber,
        string otpCode,
        bool allowTestCode,
        CancellationToken cancellationToken = default)
    {
        if (allowTestCode && otpCode == TestOtpCode)
        {
            _logger.LogInformation("Test login OTP used for phone {Phone}", phoneNumber);
            return true;
        }

        var otp = await _loginOtpRepository.GetValidOtpAsync(phoneNumber, otpCode, cancellationToken);
        return otp != null;
    }

    public async Task<bool> IsReviewerBypassActiveAsync(int userId, CancellationToken cancellationToken = default)
    {
        var reviewer = await _reviewerAccountRepository.GetActiveByUserIdAsync(userId, cancellationToken);
        return reviewer is not null;
    }

    public Task<LoginOtp?> GetValidLoginOtpAsync(
        string phoneNumber,
        string otpCode,
        CancellationToken cancellationToken = default) =>
        _loginOtpRepository.GetValidOtpAsync(phoneNumber, otpCode, cancellationToken);

    public Task MarkLoginOtpUsedAsync(int otpId, int? userId, CancellationToken cancellationToken = default) =>
        _loginOtpRepository.MarkAsUsedAsync(otpId, userId, cancellationToken);

    /// <summary>
    /// Staging and Development never send real login OTP email/SMS (use test code / logs instead).
    /// </summary>
    private bool ShouldSkipOtpDelivery() =>
        _hostEnvironment.IsDevelopment() || _hostEnvironment.IsStaging();

    private bool IsTestCodeAllowed(string otpCode) =>
        otpCode == TestOtpCode
        && (_hostEnvironment.IsDevelopment() || _hostEnvironment.IsStaging());

    private static string GenerateCode(int length)
    {
        var random = new Random();
        var min = (int)Math.Pow(10, length - 1);
        var max = (int)Math.Pow(10, length) - 1;
        return random.Next(min, max + 1).ToString();
    }
}
