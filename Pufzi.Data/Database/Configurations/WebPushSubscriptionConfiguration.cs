using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Pufzi.Data.Database.Entities;

namespace Pufzi.Data.Database.Configurations;

public class WebPushSubscriptionConfiguration : IEntityTypeConfiguration<WebPushSubscription>
{
    public void Configure(
        EntityTypeBuilder<WebPushSubscription> builder)
    {
        builder.ToTable("WebPushSubscriptions", table =>
        {
            table.HasCheckConstraint(
                "CK_WebPushSubscriptions_Language",
                "\"Language\" IN ('ro', 'en', 'hu')");

            table.HasCheckConstraint(
                "CK_WebPushSubscriptions_SessionId",
                """
                "SessionId" <>
                '00000000-0000-0000-0000-000000000000'::uuid
                """);

            table.HasCheckConstraint(
                "CK_WebPushSubscriptions_RegistrationVersion",
                "\"RegistrationVersion\" >= 0");

            table.HasCheckConstraint(
                "CK_WebPushSubscriptions_Endpoint",
                "\"Endpoint\" LIKE 'https://%'");

            table.HasCheckConstraint(
                "CK_WebPushSubscriptions_EndpointHash",
                "\"EndpointHash\" ~ '^[0-9a-f]{64}$'");

            table.HasCheckConstraint(
                "CK_WebPushSubscriptions_P256dh",
                "char_length(btrim(\"P256dh\")) > 0");

            table.HasCheckConstraint(
                "CK_WebPushSubscriptions_Auth",
                "char_length(btrim(\"Auth\")) > 0");

            table.HasCheckConstraint(
                "CK_WebPushSubscriptions_ActiveState",
                """
                ("IsActive" = TRUE AND "DeactivatedAt" IS NULL)
                OR
                ("IsActive" = FALSE AND "DeactivatedAt" IS NOT NULL)
                """);

            table.HasCheckConstraint(
                "CK_WebPushSubscriptions_Dates",
                """
                "UpdatedAt" >= "CreatedAt"
                AND
                ("LastSeenAt" IS NULL OR "LastSeenAt" >= "CreatedAt")
                AND
                (
                    "LastSuccessfulPushAt" IS NULL
                    OR "LastSuccessfulPushAt" >= "CreatedAt"
                )
                AND
                (
                    "DeactivatedAt" IS NULL
                    OR "DeactivatedAt" >= "CreatedAt"
                )
                """);
        });

        builder.HasKey(x => x.Id);

        builder.Property(x => x.Endpoint)
            .HasMaxLength(4096)
            .IsRequired();

        builder.Property(x => x.EndpointHash)
            .HasMaxLength(64)
            .IsRequired();

        builder.Property(x => x.P256dh)
            .HasMaxLength(256)
            .IsRequired();

        builder.Property(x => x.Auth)
            .HasMaxLength(128)
            .IsRequired();

        builder.Property(x => x.Language)
            .HasMaxLength(2)
            .HasDefaultValue("ro")
            .IsRequired();

        builder.Property(x => x.UserAgent)
            .HasMaxLength(1024);

        builder.Property(x => x.IsActive)
            .HasDefaultValue(true);

        builder.Property(x => x.RegistrationVersion)
            .HasDefaultValue(0L)
            .IsConcurrencyToken();

        builder.Property(x => x.CreatedAt)
            .IsRequired();

        builder.Property(x => x.UpdatedAt)
            .IsRequired();

        builder.HasOne(x => x.User)
            .WithMany()
            .HasForeignKey(x => x.UserId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(x => x.EndpointHash)
            .IsUnique();

        builder.HasIndex(x => new
        {
            x.UserId,
            x.IsActive
        });

        builder.HasIndex(x => new
        {
            x.UserId,
            x.SessionId,
            x.IsActive
        });

        builder.HasIndex(x => x.ExpiresAt)
            .HasFilter(
                """
                "IsActive" = TRUE
                AND "ExpiresAt" IS NOT NULL
                """);

        builder.HasIndex(x => x.DeactivatedAt)
            .HasFilter("\"IsActive\" = FALSE");
    }
}