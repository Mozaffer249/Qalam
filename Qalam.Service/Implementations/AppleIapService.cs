using System.Globalization;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using Qalam.Data.DTOs.Payment;
using Qalam.Data.Helpers;
using Qalam.Service.Abstracts;
using Qalam.Service.Security.Apple;

namespace Qalam.Service.Implementations;

public class AppleIapService : IAppleIapService
{
    // Token claim names. Kept short to limit JWT size (applicationUsername is only 128 chars).
    private const string ClaimTargetKind = "k";
    private const string ClaimTargetId = "tid";
    private const string ClaimProductId = "prd";
    private const string ClaimAmountSar = "amt";

    private readonly AppleIapSettings _settings;
    private readonly IHttpClientFactory _http;
    private readonly IAppleJwsVerifier _jwsVerifier;
    private readonly ILogger<AppleIapService> _logger;

    public AppleIapService(
        IOptions<AppleIapSettings> settings,
        IHttpClientFactory http,
        IAppleJwsVerifier jwsVerifier,
        ILogger<AppleIapService> logger)
    {
        _settings = settings.Value;
        _http = http;
        _jwsVerifier = jwsVerifier;
        _logger = logger;
    }

    // ── product resolution ─────────────────────────────────────────────────

    public string? ResolveProductId(decimal amountSar) =>
        _settings.ResolveProductId(amountSar);

    // ── transaction token ──────────────────────────────────────────────────

    public string CreateTransactionToken(IapTokenClaims claims)
    {
        if (string.IsNullOrWhiteSpace(_settings.TokenSigningSecret) || _settings.TokenSigningSecret.Length < 32)
            throw new InvalidOperationException(
                "AppleIapSettings__TokenSigningSecret is not configured or is shorter than 32 characters. " +
                "Generate a value with `openssl rand -base64 32` and set it in the target environment.");

        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_settings.TokenSigningSecret));
        var creds = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

        var jwtClaims = new[]
        {
            new Claim(ClaimTypes.NameIdentifier, claims.UserId.ToString(CultureInfo.InvariantCulture)),
            new Claim(ClaimTargetKind, ((int)claims.Kind).ToString(CultureInfo.InvariantCulture)),
            new Claim(ClaimTargetId, claims.TargetId.ToString(CultureInfo.InvariantCulture)),
            new Claim(ClaimProductId, claims.ProductId),
            new Claim(ClaimAmountSar, claims.AmountSar.ToString("F2", CultureInfo.InvariantCulture)),
        };

        var token = new JwtSecurityToken(
            issuer: "qalam-iap",
            audience: "apple-iap",
            claims: jwtClaims,
            expires: DateTime.UtcNow.AddHours(1),
            signingCredentials: creds);

        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    public bool TryParseTransactionToken(string token, out IapTokenClaims claims)
    {
        claims = default!;

        try
        {
            var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_settings.TokenSigningSecret));
            var handler = new JwtSecurityTokenHandler
            {
                // Keep short claim names as-written. Default is to remap e.g. "tid" -> "tenantid".
                MapInboundClaims = false,
            };
            var principal = handler.ValidateToken(token, new TokenValidationParameters
            {
                ValidateIssuer = true,
                ValidIssuer = "qalam-iap",
                ValidateAudience = true,
                ValidAudience = "apple-iap",
                ValidateLifetime = true,
                IssuerSigningKey = key,
                ClockSkew = TimeSpan.FromMinutes(2)
            }, out _);

            var uidClaim = principal.FindFirst(ClaimTypes.NameIdentifier)?.Value
                          ?? principal.FindFirst("nameid")?.Value
                          ?? principal.FindFirst("sub")?.Value;
            var kindClaim = principal.FindFirst(ClaimTargetKind)?.Value;
            var tidClaim = principal.FindFirst(ClaimTargetId)?.Value;
            var prdClaim = principal.FindFirst(ClaimProductId)?.Value;
            var amtClaim = principal.FindFirst(ClaimAmountSar)?.Value;

            if (string.IsNullOrEmpty(uidClaim) ||
                string.IsNullOrEmpty(kindClaim) ||
                string.IsNullOrEmpty(tidClaim) ||
                string.IsNullOrEmpty(prdClaim) ||
                string.IsNullOrEmpty(amtClaim))
            {
                _logger.LogWarning(
                    "IAP token missing claim(s). uid={UidSet} kind={KindSet} tid={TidSet} prd={PrdSet} amt={AmtSet} availableClaims={Claims}",
                    !string.IsNullOrEmpty(uidClaim),
                    !string.IsNullOrEmpty(kindClaim),
                    !string.IsNullOrEmpty(tidClaim),
                    !string.IsNullOrEmpty(prdClaim),
                    !string.IsNullOrEmpty(amtClaim),
                    string.Join(",", principal.Claims.Select(c => c.Type)));
                return false;
            }

            if (!int.TryParse(uidClaim, NumberStyles.Integer, CultureInfo.InvariantCulture, out var userId) ||
                !int.TryParse(kindClaim, NumberStyles.Integer, CultureInfo.InvariantCulture, out var kindRaw) ||
                !int.TryParse(tidClaim, NumberStyles.Integer, CultureInfo.InvariantCulture, out var targetId) ||
                !decimal.TryParse(amtClaim, NumberStyles.Number, CultureInfo.InvariantCulture, out var amount))
            {
                _logger.LogWarning("IAP token claim parse failed. uid={Uid} kind={Kind} tid={Tid} amt={Amt}",
                    uidClaim, kindClaim, tidClaim, amtClaim);
                return false;
            }

            if (!Enum.IsDefined(typeof(IapTargetKind), kindRaw))
            {
                _logger.LogWarning("IAP token kind out of range: {Kind}", kindRaw);
                return false;
            }

            claims = new IapTokenClaims((IapTargetKind)kindRaw, targetId, userId, prdClaim, amount);
            return true;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "IAP transactionToken validation failed (exception)");
            return false;
        }
    }

    // ── Apple App Store Server API verification ────────────────────────────

    public async Task<AppleTransactionInfo?> VerifyTransactionAsync(
        string transactionId, CancellationToken ct = default)
    {
        if (!_settings.Enabled)
            return null; // disabled — caller falls through to mock/dev path

        if (string.IsNullOrEmpty(_settings.PrivateKeyPem) ||
            string.IsNullOrEmpty(_settings.IssuerId) ||
            string.IsNullOrEmpty(_settings.KeyId))
        {
            _logger.LogWarning("AppleIapSettings incomplete; skipping App Store Server API verification");
            return null;
        }

        try
        {
            var jwt = BuildAppleApiJwt();
            var baseUrl = _settings.UseSandbox
                ? "https://api.storekit-sandbox.itunes.apple.com"
                : "https://api.storekit.itunes.apple.com";
            var url = $"{baseUrl}/inApps/v1/transactions/{transactionId}";

            var client = _http.CreateClient();
            client.DefaultRequestHeaders.Authorization =
                new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", jwt);

            var response = await client.GetAsync(url, ct);
            var body = await response.Content.ReadAsStringAsync(ct);

            if (!response.IsSuccessStatusCode)
            {
                _logger.LogWarning(
                    "App Store Server API returned {StatusCode} for transaction {TransactionId}: {Body}",
                    (int)response.StatusCode, transactionId, body);
                return null;
            }

            // Response body is a JWS (signed JWT) carrying the transaction info.
            // Verify the signature against Apple's root CA chain before trusting any field.
            using var doc = JsonDocument.Parse(body);
            if (!doc.RootElement.TryGetProperty("signedTransactionInfo", out var jwsEl))
            {
                _logger.LogWarning("App Store response missing signedTransactionInfo for {TransactionId}", transactionId);
                return null;
            }

            var payloadJson = _jwsVerifier.VerifyAndGetRawPayload(jwsEl.GetString() ?? string.Empty);
            if (payloadJson == null)
            {
                _logger.LogWarning("App Store signedTransactionInfo failed JWS verification for {TransactionId}", transactionId);
                return null;
            }

            return ParseTransactionInfo(payloadJson);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to verify Apple transaction {TransactionId}", transactionId);
            return null;
        }
    }

    // ── helpers ────────────────────────────────────────────────────────────

    private string BuildAppleApiJwt()
    {
        // Strip PEM header/footer and whitespace from the private key
        var pem = _settings.PrivateKeyPem
            .Replace("-----BEGIN PRIVATE KEY-----", "")
            .Replace("-----END PRIVATE KEY-----", "")
            .Replace("-----BEGIN EC PRIVATE KEY-----", "")
            .Replace("-----END EC PRIVATE KEY-----", "")
            .Replace("\r", "")
            .Replace("\n", "")
            .Trim();

        var keyBytes = Convert.FromBase64String(pem);
        using var ecdsa = ECDsa.Create();
        ecdsa.ImportPkcs8PrivateKey(keyBytes, out _);

        var key = new ECDsaSecurityKey(ecdsa) { KeyId = _settings.KeyId };
        var creds = new SigningCredentials(key, SecurityAlgorithms.EcdsaSha256);

        var now = DateTimeOffset.UtcNow;
        var descriptor = new SecurityTokenDescriptor
        {
            Issuer = _settings.IssuerId,
            Audience = "appstoreconnect-v1",
            IssuedAt = now.UtcDateTime,
            Expires = now.AddMinutes(5).UtcDateTime,
            SigningCredentials = creds,
            Claims = new Dictionary<string, object>
            {
                ["bid"] = _settings.BundleId
            }
        };

        var handler = new JwtSecurityTokenHandler();
        return handler.CreateEncodedJwt(descriptor);
    }

    private static AppleTransactionInfo? ParseTransactionInfo(string payloadJson)
    {
        try
        {
            using var doc = JsonDocument.Parse(payloadJson);
            var root = doc.RootElement;

            return new AppleTransactionInfo
            {
                BundleId = root.TryGetProperty("bundleId", out var b) ? b.GetString() ?? "" : "",
                ProductId = root.TryGetProperty("productId", out var p) ? p.GetString() ?? "" : "",
                ApplicationUsername = root.TryGetProperty("appAccountToken", out var a) ? a.GetString() ?? "" : "",
                Environment = root.TryGetProperty("environment", out var e) ? e.GetString() ?? "" : "",
                PurchaseDateMs = root.TryGetProperty("purchaseDate", out var d) ? d.GetInt64() : 0,
                TransactionId = root.TryGetProperty("transactionId", out var t) ? t.GetString() ?? "" : "",
            };
        }
        catch
        {
            return null;
        }
    }
}
