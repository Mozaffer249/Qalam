using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Logging;

namespace Qalam.Service.Security.Apple;

/// <summary>
/// Verifies Apple-signed JWS payloads (signedTransactionInfo, signedPayload,
/// signedRenewalInfo) against Apple's Root CA chain.
/// </summary>
/// <remarks>
/// Apple signs App Store Server API responses and App Store Server Notifications V2
/// using ES256 with a leaf certificate chained to AppleRootCA-G2 or AppleRootCA-G3.
/// The x5c header carries the full chain (leaf → intermediate → root).
/// </remarks>
public interface IAppleJwsVerifier
{
    /// <summary>
    /// Verifies the JWS signature against Apple's trusted roots and, on success,
    /// deserializes the payload as <typeparamref name="T"/>. Returns null on any
    /// verification failure (logged at Warning).
    /// </summary>
    T? Verify<T>(string jws) where T : class;

    /// <summary>
    /// Verifies the JWS signature and returns the raw payload JSON on success.
    /// Lets callers inspect top-level fields before deciding what DTO to bind to.
    /// </summary>
    string? VerifyAndGetRawPayload(string jws);
}

public sealed class AppleJwsVerifier : IAppleJwsVerifier
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
    };

    private readonly ILogger<AppleJwsVerifier> _logger;

    public AppleJwsVerifier(ILogger<AppleJwsVerifier> logger)
    {
        _logger = logger;
    }

    public T? Verify<T>(string jws) where T : class
    {
        var raw = VerifyAndGetRawPayload(jws);
        if (raw == null) return null;

        try
        {
            return JsonSerializer.Deserialize<T>(raw, JsonOptions);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Apple JWS payload could not be deserialized to {Type}", typeof(T).Name);
            return null;
        }
    }

    public string? VerifyAndGetRawPayload(string jws)
    {
        if (string.IsNullOrWhiteSpace(jws))
        {
            _logger.LogWarning("Apple JWS verification called with empty input");
            return null;
        }

        var parts = jws.Split('.');
        if (parts.Length != 3)
        {
            _logger.LogWarning("Apple JWS has {Count} segments, expected 3", parts.Length);
            return null;
        }

        var (headerSeg, payloadSeg, signatureSeg) = (parts[0], parts[1], parts[2]);

        // ── 1. Parse header, require alg=ES256 and extract x5c chain ────────
        JsonElement header;
        try
        {
            header = JsonDocument.Parse(Base64UrlDecode(headerSeg)).RootElement;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Apple JWS header is not valid JSON");
            return null;
        }

        if (!header.TryGetProperty("alg", out var algEl) || algEl.GetString() != "ES256")
        {
            _logger.LogWarning("Apple JWS header alg != ES256 (got {Alg})",
                header.TryGetProperty("alg", out var a) ? a.GetString() : "<missing>");
            return null;
        }

        if (!header.TryGetProperty("x5c", out var x5cEl) || x5cEl.ValueKind != JsonValueKind.Array || x5cEl.GetArrayLength() == 0)
        {
            _logger.LogWarning("Apple JWS header missing x5c chain");
            return null;
        }

        X509Certificate2 leaf;
        var chainCerts = new List<X509Certificate2>();
        try
        {
            foreach (var entry in x5cEl.EnumerateArray())
            {
                var certBytes = Convert.FromBase64String(entry.GetString() ?? string.Empty);
                chainCerts.Add(new X509Certificate2(certBytes));
            }
            leaf = chainCerts[0];
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Apple JWS x5c certificates could not be parsed");
            DisposeCerts(chainCerts);
            return null;
        }

        try
        {
            // ── 2. Build a chain pinned to Apple's trusted roots ────────────
            using var chain = new X509Chain();
            chain.ChainPolicy.RevocationMode = X509RevocationMode.NoCheck;
            chain.ChainPolicy.VerificationFlags = X509VerificationFlags.NoFlag;
            chain.ChainPolicy.TrustMode = X509ChainTrustMode.CustomRootTrust;
            chain.ChainPolicy.CustomTrustStore.Clear();
            chain.ChainPolicy.CustomTrustStore.AddRange(AppleRootCertificates.Roots);

            // Supply intermediates from the x5c header so the builder does not need to go online.
            for (int i = 1; i < chainCerts.Count; i++)
                chain.ChainPolicy.ExtraStore.Add(chainCerts[i]);

            if (!chain.Build(leaf))
            {
                var statuses = string.Join(", ", chain.ChainStatus.Select(s => $"{s.Status}:{s.StatusInformation.Trim()}"));
                _logger.LogWarning("Apple JWS certificate chain did not validate: {Statuses}", statuses);
                return null;
            }

            // ── 3. Verify ES256 signature over "<headerSeg>.<payloadSeg>" ───
            byte[] signingInput = Encoding.ASCII.GetBytes(headerSeg + "." + payloadSeg);
            byte[] signature = Base64UrlDecode(signatureSeg);

            using var ecdsa = leaf.GetECDsaPublicKey()
                ?? throw new CryptographicException("Leaf certificate has no ECDSA public key.");

            // Apple issues ES256 signatures in IEEE P1363 (r||s) format — .NET's default for ES256.
            if (!ecdsa.VerifyData(signingInput, signature, HashAlgorithmName.SHA256))
            {
                _logger.LogWarning("Apple JWS signature verification failed");
                return null;
            }

            return Encoding.UTF8.GetString(Base64UrlDecode(payloadSeg));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Apple JWS verification threw");
            return null;
        }
        finally
        {
            DisposeCerts(chainCerts);
        }
    }

    private static byte[] Base64UrlDecode(string input)
    {
        var padded = input.Replace('-', '+').Replace('_', '/');
        switch (padded.Length % 4)
        {
            case 2: padded += "=="; break;
            case 3: padded += "="; break;
        }
        return Convert.FromBase64String(padded);
    }

    private static void DisposeCerts(List<X509Certificate2> certs)
    {
        foreach (var c in certs) c.Dispose();
    }
}
