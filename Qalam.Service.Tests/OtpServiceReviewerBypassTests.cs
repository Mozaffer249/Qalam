using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Qalam.Data.DTOs.Auth;
using Qalam.Data.Entity.Common.Enums;
using Qalam.Data.Entity.Identity;
using Qalam.Infrastructure.Abstracts;
using Qalam.Service.Abstracts;
using Qalam.Service.Email;
using Qalam.Service.Implementations;
using Qalam.Service.Models;
using Xunit;

namespace Qalam.Service.Tests;

/// <summary>
/// Guards the production per-account OTP bypass used for app-store reviewer test accounts.
/// The non-reviewer prod case must still reject "1234" — that is the core invariant protecting
/// every real student in production.
/// </summary>
public class OtpServiceReviewerBypassTests
{
    private static OtpService CreateService(
        IReviewerAccountRepository reviewerRepo,
        ILoginOtpRepository loginOtpRepo,
        IHostEnvironment env,
        ISmsService? smsService = null,
        IEmailService? emailService = null)
    {
        var phoneOtp = new Mock<IPhoneOtpRepository>().Object;
        var authLoginOtpHelper = new AuthLoginOtpHelper();
        return new OtpService(
            phoneOtp,
            loginOtpRepo,
            reviewerRepo,
            emailService ?? new Mock<IEmailService>().Object,
            smsService ?? new Mock<ISmsService>().Object,
            authLoginOtpHelper,
            env,
            NullLogger<OtpService>.Instance);
    }

    private static IHostEnvironment Env(string name)
    {
        var mock = new Mock<IHostEnvironment>();
        mock.SetupGet(e => e.EnvironmentName).Returns(name);
        return mock.Object;
    }

    [Fact]
    public async Task VerifyLoginOtpAsync_ProdNonReviewer_RejectsFixedCode_RegressionGuard()
    {
        // Plain Production user, no reviewer flag: "1234" must NOT be accepted. This is the
        // guard that keeps every real student protected from the test-code bypass in prod.
        var reviewerRepo = new Mock<IReviewerAccountRepository>();
        var loginOtpRepo = new Mock<ILoginOtpRepository>();
        loginOtpRepo
            .Setup(r => r.GetValidOtpAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((LoginOtp?)null);
        var sut = CreateService(reviewerRepo.Object, loginOtpRepo.Object, Env("Production"));

        var ok = await sut.VerifyLoginOtpAsync("501234567", IOtpService.TestOtpCode, allowTestCode: false);

        Assert.False(ok);
    }

    [Fact]
    public async Task VerifyLoginOtpAsync_AllowTestCodeTrue_AcceptsFixedCode()
    {
        // When the caller determined the bypass is allowed (reviewer flag or dev/staging env),
        // VerifyLoginOtpAsync short-circuits on "1234" and returns true regardless of env.
        var sut = CreateService(
            new Mock<IReviewerAccountRepository>().Object,
            new Mock<ILoginOtpRepository>().Object,
            Env("Production"));

        var ok = await sut.VerifyLoginOtpAsync("501234567", IOtpService.TestOtpCode, allowTestCode: true);

        Assert.True(ok);
    }

    [Fact]
    public async Task VerifyLoginOtpAsync_AllowTestCodeTrue_RejectsWrongCode()
    {
        // allowTestCode only short-circuits for the TestOtpCode constant. Any other value
        // still falls through to the normal validation path (which has no record here).
        var loginOtpRepo = new Mock<ILoginOtpRepository>();
        loginOtpRepo
            .Setup(r => r.GetValidOtpAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((LoginOtp?)null);
        var sut = CreateService(
            new Mock<IReviewerAccountRepository>().Object,
            loginOtpRepo.Object,
            Env("Production"));

        var ok = await sut.VerifyLoginOtpAsync("501234567", "9999", allowTestCode: true);

        Assert.False(ok);
    }

    [Fact]
    public async Task IsReviewerBypassActiveAsync_WhenActiveRowExists_ReturnsTrue()
    {
        var reviewerRepo = new Mock<IReviewerAccountRepository>();
        reviewerRepo
            .Setup(r => r.GetActiveByUserIdAsync(42, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ReviewerAccount { Id = 1, UserId = 42, IsActive = true });
        var sut = CreateService(
            reviewerRepo.Object,
            new Mock<ILoginOtpRepository>().Object,
            Env("Production"));

        var active = await sut.IsReviewerBypassActiveAsync(42);

        Assert.True(active);
    }

    [Fact]
    public async Task IsReviewerBypassActiveAsync_WhenNoRow_ReturnsFalse()
    {
        var reviewerRepo = new Mock<IReviewerAccountRepository>();
        reviewerRepo
            .Setup(r => r.GetActiveByUserIdAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((ReviewerAccount?)null);
        var sut = CreateService(
            reviewerRepo.Object,
            new Mock<ILoginOtpRepository>().Object,
            Env("Production"));

        var active = await sut.IsReviewerBypassActiveAsync(42);

        Assert.False(active);
    }

    [Fact]
    public async Task GenerateAndSendLoginOtpAsync_ProdReviewer_DoesNotSendRealSms()
    {
        // A reviewer account in Production must never trigger real SMS/email delivery —
        // app-store reviewers' numbers may not even accept messages, and saving the row
        // is enough since the fixed test code will be accepted on verify.
        var reviewerRepo = new Mock<IReviewerAccountRepository>();
        reviewerRepo
            .Setup(r => r.GetActiveByPhoneAsync("+966501234567", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ReviewerAccount { Id = 1, UserId = 42, IsActive = true });

        var loginOtpRepo = new Mock<ILoginOtpRepository>();
        loginOtpRepo
            .Setup(r => r.HasRecentOtpAsync(It.IsAny<string>(), It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);

        var sms = new Mock<ISmsService>();
        var email = new Mock<IEmailService>();

        var sut = CreateService(reviewerRepo.Object, loginOtpRepo.Object, Env("Production"), sms.Object, email.Object);

        var result = await sut.GenerateAndSendLoginOtpAsync(new LoginOtpSendOptions
        {
            CountryCode = "+966",
            PhoneNumber = "501234567",
            Persona = LoginOtpPersona.Student,
            IsNewUser = false,
            RequestEmail = null,
            ExistingUserEmail = null,
            OtpSettings = new OtpGlobalSettingsDto { Length = 4, ExpirySeconds = 300, ResendCooldownSeconds = 45 },
            PersonaSettings = new PersonaAuthSettingsDto { OtpDelivery = "Sms" },
        });

        Assert.NotNull(result);
        sms.Verify(s => s.SendSmsAsync(It.IsAny<string>(), It.IsAny<string>()), Times.Never);
        email.Verify(e => e.SendEmailAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<EmailKind>()), Times.Never);
        loginOtpRepo.Verify(r => r.AddAsync(It.IsAny<LoginOtp>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task GenerateAndSendLoginOtpAsync_ProdNonReviewer_SendsRealSms()
    {
        // Regression guard: for a normal phone in Production the real SMS path still fires.
        var reviewerRepo = new Mock<IReviewerAccountRepository>();
        reviewerRepo
            .Setup(r => r.GetActiveByPhoneAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((ReviewerAccount?)null);

        var loginOtpRepo = new Mock<ILoginOtpRepository>();
        loginOtpRepo
            .Setup(r => r.HasRecentOtpAsync(It.IsAny<string>(), It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);

        var sms = new Mock<ISmsService>();

        var sut = CreateService(reviewerRepo.Object, loginOtpRepo.Object, Env("Production"), sms.Object);

        var result = await sut.GenerateAndSendLoginOtpAsync(new LoginOtpSendOptions
        {
            CountryCode = "+966",
            PhoneNumber = "509999999",
            Persona = LoginOtpPersona.Student,
            IsNewUser = false,
            RequestEmail = null,
            ExistingUserEmail = null,
            OtpSettings = new OtpGlobalSettingsDto { Length = 4, ExpirySeconds = 300, ResendCooldownSeconds = 45 },
            PersonaSettings = new PersonaAuthSettingsDto { OtpDelivery = "Sms" },
        });

        Assert.NotNull(result);
        sms.Verify(s => s.SendSmsAsync(It.IsAny<string>(), It.IsAny<string>()), Times.Once);
    }
}
