using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Qalam.Infrastructure.Configurations.Payment;

public class PaymentConfiguration : IEntityTypeConfiguration<Qalam.Data.Entity.Payment.Payment>
{
    public void Configure(EntityTypeBuilder<Qalam.Data.Entity.Payment.Payment> builder)
    {
        builder.Property(e => e.ProviderInvoiceId).HasMaxLength(120);

        builder.HasIndex(e => new { e.PaymentProvider, e.ProviderTransactionId })
            .HasFilter("[ProviderTransactionId] IS NOT NULL");

        builder.HasIndex(e => new { e.PaymentProvider, e.ProviderInvoiceId })
            .HasFilter("[ProviderInvoiceId] IS NOT NULL");

        // Replay protection for Apple IAP: one transactionId can be recorded only once.
        // Filtered + unique so it only applies to AppleIap rows and does not disturb
        // existing gateway data where duplicate provider ids are legitimate (e.g. retries).
        builder.HasIndex(e => e.ProviderTransactionId)
            .HasDatabaseName("IX_Payments_AppleIap_TransactionId_Unique")
            .IsUnique()
            .HasFilter("[PaymentProvider] = 'AppleIap' AND [ProviderTransactionId] IS NOT NULL");
    }
}
