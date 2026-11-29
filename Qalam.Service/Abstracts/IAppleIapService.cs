using Qalam.Data.DTOs.Payment;

namespace Qalam.Service.Abstracts;

public interface IAppleIapService
{
    /// <summary>
    /// Returns the App Store product ID that covers <paramref name="amountSar"/>,
    /// or null when the amount exceeds all configured tiers.
    /// </summary>
    string? ResolveProductId(decimal amountSar);

    /// <summary>
    /// Creates a signed JWT token that encodes an IAP intent's target + payer + amount.
    /// Pass the string back to StoreKit as <c>applicationUsername</c>.
    /// </summary>
    string CreateTransactionToken(IapTokenClaims claims);

    /// <summary>
    /// Validates and decodes a token minted by <see cref="CreateTransactionToken"/>.
    /// Returns false if the token is expired, tampered, or missing required claims.
    /// </summary>
    bool TryParseTransactionToken(string token, out IapTokenClaims claims);

    /// <summary>
    /// Calls the App Store Server API to verify a completed transaction.
    /// Returns null when <c>AppleIapSettings.Enabled</c> is false (falls through to mock confirm).
    /// </summary>
    Task<AppleTransactionInfo?> VerifyTransactionAsync(string transactionId, CancellationToken ct = default);
}

/// <summary>Claims encoded in the server-minted IAP transaction token.</summary>
public sealed record IapTokenClaims(
    IapTargetKind Kind,
    int TargetId,
    int UserId,
    string ProductId,
    decimal AmountSar);

/// <summary>Minimal projection of an App Store Server API transaction.</summary>
public sealed class AppleTransactionInfo
{
    public string BundleId { get; init; } = string.Empty;
    public string ProductId { get; init; } = string.Empty;
    /// <summary>The <c>applicationUsername</c> set by the client (our transactionToken).</summary>
    public string ApplicationUsername { get; init; } = string.Empty;
    public string Environment { get; init; } = string.Empty;
    public long PurchaseDateMs { get; init; }
    public string TransactionId { get; init; } = string.Empty;
}
