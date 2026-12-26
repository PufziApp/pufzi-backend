using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Pufzi.Data.Database.Entities;
using Pufzi.Data.Database.Enums;

namespace Pufzi.Data.Database.Configurations;

public sealed class WebPushDeliveryConfiguration
    : IEntityTypeConfiguration<WebPushDelivery>
{
    public void Configure(
        EntityTypeBuilder<WebPushDelivery> builder)
    {
        builder.ToTable("WebPushDeliveries", table =>
        {
            table.HasCheckConstraint(
                "CK_WebPushDeliveries_Status",
                """
                "Status" IN (1, 2, 3, 4)
                """);

            table.HasCheckConstraint(
                "CK_WebPushDeliveries_AttemptCount",
                """
                "AttemptCount" >= 0
                """);

            table.HasCheckConstraint(
                "CK_WebPushDeliveries_RegistrationVersion",
                """
                "SubscriptionRegistrationVersion" > 0
                """);

            table.HasCheckConstraint(
                "CK_WebPushDeliveries_Lock",
                """
                (
                    "LockId" IS NULL
                    AND "LockedUntil" IS NULL
                )
                OR
                (
                    "LockId" IS NOT NULL
                    AND "LockedUntil" IS NOT NULL
                )
                """);

            table.HasCheckConstraint(
                "CK_WebPushDeliveries_CompletedState",
                """
                (
                    "Status" = 1
                    AND "CompletedAt" IS NULL
                )
                OR
                (
                    "Status" IN (2, 3, 4)
                    AND "CompletedAt" IS NOT NULL
                    AND "LockId" IS NULL
                    AND "LockedUntil" IS NULL
                )
                """);

            table.HasCheckConstraint(
                "CK_WebPushDeliveries_HttpStatusCode",
                """
                "LastHttpStatusCode" IS NULL
                OR
                "LastHttpStatusCode" BETWEEN 100 AND 599
                """);
        });

        builder.HasKey(x => x.Id);

        builder.Property(x => x.NotificationId)
            .IsRequired();

        builder.Property(x => x.WebPushSubscriptionId)
            .IsRequired();

        builder.Property(x => x.SubscriptionRegistrationVersion)
            .IsRequired();

        builder.Property(x => x.Status)
            .HasConversion<int>()
            .HasDefaultValue(
                NotificationDeliveryStatus.Pending)
            .IsRequired();

        builder.Property(x => x.AttemptCount)
            .HasDefaultValue(0)
            .IsRequired();

        builder.Property(x => x.CreatedAt)
            .IsRequired();

        builder.Property(x => x.AvailableAt)
            .IsRequired();

        builder.Property(x => x.LastError)
            .HasMaxLength(2000);

        builder.HasOne(x => x.Notification)
            .WithMany()
            .HasForeignKey(x => x.NotificationId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(x => x.WebPushSubscription)
            .WithMany()
            .HasForeignKey(x => x.WebPushSubscriptionId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(x => new
        {
            x.NotificationId,
            x.WebPushSubscriptionId
        })
            .IsUnique();

        builder.HasIndex(x => new
        {
            x.AvailableAt,
            x.LockedUntil
        })
            .HasDatabaseName(
                "IX_WebPushDeliveries_Pending")
            .HasFilter(
                """
                "Status" = 1
                """);

        builder.HasIndex(x => new
        {
            x.WebPushSubscriptionId,
            x.Status
        });

        builder.HasIndex(x => x.CompletedAt);
    }
}