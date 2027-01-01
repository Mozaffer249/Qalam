using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Qalam.Data.Entity.Messaging;

namespace Qalam.Infrastructure.Configurations.Messaging;

public class EmailDeliveryEventConfiguration : IEntityTypeConfiguration<EmailDeliveryEvent>
{
    public void Configure(EntityTypeBuilder<EmailDeliveryEvent> builder)
    {
        builder.ToTable("EmailDeliveryEvents", "messaging");
        builder.HasKey(e => e.Id);

        builder.Property(e => e.MessageId).HasMaxLength(128);
        builder.Property(e => e.ProviderMessageId).HasMaxLength(256);
        builder.Property(e => e.Email).HasMaxLength(256);
        builder.Property(e => e.EventType).IsRequired().HasMaxLength(64);
        builder.Property(e => e.SvixId).IsRequired().HasMaxLength(128);
        builder.Property(e => e.Detail).HasMaxLength(2000);

        // Dedupe webhook retries: svix-id is stable across retries of the same message.
        builder.HasIndex(e => e.SvixId).IsUnique();
        builder.HasIndex(e => e.MessageId);
        builder.HasIndex(e => e.Email);
    }
}
