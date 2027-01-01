using System.Security.Cryptography;
using System.Text;

namespace Qalam.Service.Email;

/// <summary>
/// Verifies Svix-style webhook signatures (used by Resend). The signed content is
/// "{svix-id}.{svix-timestamp}.{raw-body}", HMAC-SHA256 with the base64 portion of the
/// "whsec_..." secret, compared against each "version,signature" entry in the svix-signature header.
/// Verification is over the RAW request body — never re-serialized JSON.
/// </summary>
public static class SvixSignatureVerifier
{
    public static string ComputeSignature(string secret, string svixId, string svixTimestamp, string body)
    {
        var key = DecodeSecret(secret);
        var signedContent = $"{svixId}.{svixTimestamp}.{body}";
        using var hmac = new HMACSHA256(key);
        return Convert.ToBase64String(hmac.ComputeHash(Encoding.UTF8.GetBytes(signedContent)));
    }

    public static bool Verify(
        string secret,
        string svixId,
        string svixTimestamp,
        string body,
        string signatureHeader,
        int toleranceSeconds,
        DateTimeOffset now)
    {
        if (string.IsNullOrWhiteSpace(secret) || string.IsNullOrWhiteSpace(signatureHeader))
            return false;

        // Replay window.
        if (long.TryParse(svixTimestamp, out var ts) &&
            Math.Abs(now.ToUnixTimeSeconds() - ts) > toleranceSeconds)
            return false;

        string expected;
        try { expected = ComputeSignature(secret, svixId, svixTimestamp, body); }
        catch (FormatException) { return false; }

        foreach (var part in signatureHeader.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            var comma = part.IndexOf(',');
            var candidate = comma >= 0 ? part[(comma + 1)..] : part;
            if (FixedTimeEquals(candidate, expected))
                return true;
        }
        return false;
    }

    private static byte[] DecodeSecret(string secret)
    {
        if (secret.StartsWith("whsec_", StringComparison.Ordinal))
            secret = secret["whsec_".Length..];
        return Convert.FromBase64String(secret);
    }

    private static bool FixedTimeEquals(string a, string b)
    {
        var ba = Encoding.UTF8.GetBytes(a);
        var bb = Encoding.UTF8.GetBytes(b);
        return ba.Length == bb.Length && CryptographicOperations.FixedTimeEquals(ba, bb);
    }
}
