using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Qalam.Data.Entity.Common.Enums;
using Qalam.Data.Helpers;
using Qalam.Infrastructure.context;
using Qalam.Service.Email;
using Qalam.Service.Implementations;
using Qalam.Service.Abstracts;
using MsgResend = Qalam.MessagingApi.Configuration.ResendSettings;
using MsgKind = Qalam.MessagingApi.Models.Enums.EmailKind;

namespace Qalam.Service.Tests;

public class ResendEmailTests
{
    private const string Secret = "whsec_MfKQ9r8GKYqrTwjUPD8ILPZIo2LaLaSw"; // sample base64 secret

    // ---------- Svix signature verification ----------

    [Fact]
    public void Svix_Verify_AcceptsValidSignature()
    {
        var id = "msg_123";
        var ts = DateTimeOffset.UtcNow.ToUnixTimeSeconds().ToString();
        var body = "{\"type\":\"email.delivered\"}";
        var sig = "v1," + SvixSignatureVerifier.ComputeSignature(Secret, id, ts, body);

        Assert.True(SvixSignatureVerifier.Verify(Secret, id, ts, body, sig, 300, DateTimeOffset.UtcNow));
    }

    [Fact]
    public void Svix_Verify_RejectsTamperedBody()
    {
        var id = "msg_123";
        var ts = DateTimeOffset.UtcNow.ToUnixTimeSeconds().ToString();
        var sig = "v1," + SvixSignatureVerifier.ComputeSignature(Secret, id, ts, "{\"type\":\"email.delivered\"}");

        Assert.False(SvixSignatureVerifier.Verify(Secret, id, ts, "{\"type\":\"email.bounced\"}", sig, 300, DateTimeOffset.UtcNow));
    }

    [Fact]
    public void Svix_Verify_RejectsReplayOutsideTolerance()
    {
        var id = "msg_123";
        var oldTs = DateTimeOffset.UtcNow.AddMinutes(-10).ToUnixTimeSeconds().ToString();
        var body = "{}";
        var sig = "v1," + SvixSignatureVerifier.ComputeSignature(Secret, id, oldTs, body);

        Assert.False(SvixSignatureVerifier.Verify(Secret, id, oldTs, body, sig, 300, DateTimeOffset.UtcNow));
    }

    // ---------- Sender resolution + staging allowlist ----------

    [Fact]
    public void ResolveFromAddress_MapsKindToPrefix()
    {
        var s = new MsgResend { SendingDomain = "staging-notify.qalam.net.sa" };
        Assert.Equal("otp@staging-notify.qalam.net.sa", s.ResolveFromAddress(MsgKind.Otp));
        Assert.Equal("billing@staging-notify.qalam.net.sa", s.ResolveFromAddress(MsgKind.Billing));
        Assert.Equal("noreply@staging-notify.qalam.net.sa", s.ResolveFromAddress(MsgKind.NoReply));
    }

    [Fact]
    public void IsRecipientAllowed_AllowsEveryoneWhenUnrestricted()
    {
        var s = new MsgResend { RestrictRecipients = false };
        Assert.True(s.IsRecipientAllowed("anyone@example.com"));
    }

    [Fact]
    public void IsRecipientAllowed_RestrictsToAllowlistCsv()
    {
        var s = new MsgResend
        {
            RestrictRecipients = true,
            AllowedRecipientsCsv = "tester@qalam.net.sa, qa@qalam.net.sa"
        };
        Assert.True(s.IsRecipientAllowed("QA@qalam.net.sa"));   // case-insensitive
        Assert.False(s.IsRecipientAllowed("real.user@gmail.com"));
    }

    // ---------- Webhook processing (delivered records, bounce suppresses, dedupe) ----------

    private static ApplicationDBContext CreateDb()
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["EncryptionSettings:Key"] = "0123456789abcdef0123456789abcdef",
            })
            .Build();
        var options = new DbContextOptionsBuilder<ApplicationDBContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .ConfigureWarnings(w => w.Ignore(InMemoryEventId.TransactionIgnoredWarning))
            .Options;
        return new ApplicationDBContext(options, config);
    }

    private static (ResendWebhookService svc, ApplicationDBContext db) BuildService()
    {
        var db = CreateDb();
        var settings = Options.Create(new ResendWebhookSettings { WebhookSigningSecret = Secret, ToleranceSeconds = 300 });
        var suppression = new EmailSuppressionService(db, NullLogger<EmailSuppressionService>.Instance);
        var svc = new ResendWebhookService(settings, suppression, db, NullLogger<ResendWebhookService>.Instance);
        return (svc, db);
    }

    private static Dictionary<string, string> SignedHeaders(string body, out string id)
    {
        id = "msg_" + Guid.NewGuid().ToString("N");
        var ts = DateTimeOffset.UtcNow.ToUnixTimeSeconds().ToString();
        var sig = "v1," + SvixSignatureVerifier.ComputeSignature(Secret, id, ts, body);
        return new Dictionary<string, string>
        {
            ["svix-id"] = id,
            ["svix-timestamp"] = ts,
            ["svix-signature"] = sig
        };
    }

    [Fact]
    public async Task Webhook_DeliveredEvent_RecordsAndDoesNotSuppress()
    {
        var (svc, db) = BuildService();
        var body = "{\"type\":\"email.delivered\",\"data\":{\"email_id\":\"re_1\",\"to\":[\"user@example.com\"]," +
                   "\"headers\":[{\"name\":\"X-Qalam-Message-Id\",\"value\":\"mid-1\"}]}}";
        var headers = SignedHeaders(body, out _);

        var result = await svc.HandleAsync(body, headers);

        Assert.Equal(ResendWebhookStatus.Ok, result.Status);
        Assert.Equal(1, await db.EmailDeliveryEvents.CountAsync());
        Assert.Equal("mid-1", (await db.EmailDeliveryEvents.FirstAsync()).MessageId);
        Assert.False(await db.EmailSuppressions.AnyAsync());
    }

    [Fact]
    public async Task Webhook_BounceEvent_SuppressesRecipient()
    {
        var (svc, db) = BuildService();
        var body = "{\"type\":\"email.bounced\",\"data\":{\"email_id\":\"re_2\",\"to\":[\"bounce@example.com\"]," +
                   "\"bounce\":{\"type\":\"HardBounce\"}}}";
        var headers = SignedHeaders(body, out _);

        var result = await svc.HandleAsync(body, headers);

        Assert.Equal(ResendWebhookStatus.Ok, result.Status);
        Assert.True(await db.EmailSuppressions.AnyAsync(s => s.Email == "bounce@example.com"));
    }

    [Fact]
    public async Task Webhook_DuplicateSvixId_IgnoredSecondTime()
    {
        var (svc, db) = BuildService();
        var body = "{\"type\":\"email.delivered\",\"data\":{\"email_id\":\"re_3\",\"to\":[\"dup@example.com\"]}}";
        var headers = SignedHeaders(body, out _);

        var first = await svc.HandleAsync(body, headers);
        var second = await svc.HandleAsync(body, headers); // same svix-id

        Assert.Equal(ResendWebhookStatus.Ok, first.Status);
        Assert.Equal(ResendWebhookStatus.Duplicate, second.Status);
        Assert.Equal(1, await db.EmailDeliveryEvents.CountAsync());
    }

    [Fact]
    public async Task Webhook_InvalidSignature_Rejected()
    {
        var (svc, _) = BuildService();
        var body = "{\"type\":\"email.delivered\",\"data\":{}}";
        var headers = new Dictionary<string, string>
        {
            ["svix-id"] = "msg_x",
            ["svix-timestamp"] = DateTimeOffset.UtcNow.ToUnixTimeSeconds().ToString(),
            ["svix-signature"] = "v1,not-a-valid-signature"
        };

        var result = await svc.HandleAsync(body, headers);
        Assert.Equal(ResendWebhookStatus.InvalidSignature, result.Status);
    }
}
