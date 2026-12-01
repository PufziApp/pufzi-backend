using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Pufzi.Data.Database.Entities;
using Pufzi.Data.Database.Enums;

namespace Pufzi.Data.Database.Configurations;

public sealed class NotificationDeliveryConfiguration
    : IEntityTypeConfiguration<NotificationDelivery>
{
    public void Configure(
        EntityTypeBuilder<NotificationDelivery> builder)
    {
        builder.ToTable("NotificationDeliveries", table =>
        {
            table.HasCheckConstraint(
                "CK_NotificationDeliveries_Status",
                """
                "Status" IN (1, 2, 3, 4)
                """);

            table.HasCheckConstraint(
                "CK_NotificationDeliveries_AttemptCount",
                """
                "AttemptCount" >= 0
                """);

            table.HasCheckConstraint(
                "CK_NotificationDeliveries_Lock",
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
                "CK_NotificationDeliveries_CompletedState",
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
        });

        builder.HasKey(x => x.Id);

        builder.Property(x => x.NotificationId)
            .IsRequired();

        builder.Property(x => x.UserDeviceId)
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

        builder.Property(x => x.ProviderMessageId)
            .HasMaxLength(512);

        builder.Property(x => x.LastError)
            .HasMaxLength(2000);

        builder.HasOne(x => x.Notification)
            .WithMany()
            .HasForeignKey(x => x.NotificationId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(x => x.UserDevice)
            .WithMany()
            .HasForeignKey(x => x.UserDeviceId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(x => new
        {
            x.NotificationId,
            x.UserDeviceId
        })
            .IsUnique();

        builder.HasIndex(x => new
        {
            x.AvailableAt,
            x.LockedUntil
        })
            .HasDatabaseName(
                "IX_NotificationDeliveries_Pending")
            .HasFilter(
                """
                "Status" = 1
                """);

        builder.HasIndex(x => new
        {
            x.UserDeviceId,
            x.Status
        });

        builder.HasIndex(x => x.CompletedAt);
    }
}