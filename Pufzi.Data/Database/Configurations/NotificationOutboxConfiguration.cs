using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Pufzi.Data.Database.Entities;

namespace Pufzi.Data.Database.Configurations;

public class NotificationOutboxConfiguration
    : IEntityTypeConfiguration<NotificationOutbox>
{
    public void Configure(
        EntityTypeBuilder<NotificationOutbox> builder)
    {
        builder.ToTable("NotificationOutbox", table =>
        {
            table.HasCheckConstraint(
                "CK_NotificationOutbox_AttemptCount",
                "\"AttemptCount\" >= 0");

            table.HasCheckConstraint(
                "CK_NotificationOutbox_Lock",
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
                "CK_NotificationOutbox_FinalState",
                """
                NOT (
                    "ProcessedAt" IS NOT NULL
                    AND "FailedAt" IS NOT NULL
                )
                """);

            table.HasCheckConstraint(
                "CK_NotificationOutbox_FinalStateLock",
                """
                (
                    "ProcessedAt" IS NULL
                    AND "FailedAt" IS NULL
                )
                OR
                (
                    "LockId" IS NULL
                    AND "LockedUntil" IS NULL
                )
                """);
        });

        builder.HasKey(x => x.Id);

        builder.Property(x => x.CreatedAt)
            .IsRequired();

        builder.Property(x => x.AvailableAt)
            .IsRequired();

        builder.Property(x => x.AttemptCount)
            .HasDefaultValue(0)
            .IsRequired();

        builder.Property(x => x.LastError)
            .HasMaxLength(2000);

        builder.HasOne(x => x.Notification)
            .WithMany()
            .HasForeignKey(x => x.NotificationId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(x => x.NotificationId)
            .IsUnique();

        builder.HasIndex(x => new
        {
            x.AvailableAt,
            x.LockedUntil
        })
        .HasDatabaseName(
            "IX_NotificationOutbox_Pending")
        .HasFilter(
            "\"ProcessedAt\" IS NULL " +
            "AND \"FailedAt\" IS NULL");

        builder.HasIndex(x => x.ProcessedAt);

        builder.HasIndex(x => x.FailedAt);
    }
}