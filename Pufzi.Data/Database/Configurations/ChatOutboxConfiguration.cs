using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Pufzi.Data.Database.Entities;

namespace Pufzi.Data.Database.Configurations;

public class ChatOutboxConfiguration : IEntityTypeConfiguration<ChatOutbox>
{
    public void Configure(
        EntityTypeBuilder<ChatOutbox> builder)
    {
        builder.ToTable("ChatOutbox", table =>
        {
            table.HasCheckConstraint(
                "CK_ChatOutbox_Type",
                "\"Type\" BETWEEN 1 AND 8");

            table.HasCheckConstraint(
                "CK_ChatOutbox_AttemptCount",
                "\"AttemptCount\" >= 0");

            table.HasCheckConstraint(
                "CK_ChatOutbox_DataJson",
                "jsonb_typeof(\"DataJson\") = 'object'");

            table.HasCheckConstraint(
                "CK_ChatOutbox_TerminalState",
                """
                "ProcessedAt" IS NULL
                OR
                "FailedAt" IS NULL
                """);

            table.HasCheckConstraint(
                "CK_ChatOutbox_LockPair",
                """
                ("LockId" IS NULL AND "LockedUntil" IS NULL)
                OR
                ("LockId" IS NOT NULL AND "LockedUntil" IS NOT NULL)
                """);

            table.HasCheckConstraint(
                "CK_ChatOutbox_TerminalLock",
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

            table.HasCheckConstraint(
                "CK_ChatOutbox_ProcessedState",
                """
                "ProcessedAt" IS NULL
                OR
                (
                    "SignalRProcessedAt" IS NOT NULL
                    AND "NotificationsProcessedAt" IS NOT NULL
                )
                """);

            table.HasCheckConstraint(
                "CK_ChatOutbox_MessageRequired",
                """
                "Type" NOT IN (2, 3, 4, 6, 7)
                OR
                "ChatMessageId" IS NOT NULL
                """);

            table.HasCheckConstraint(
                "CK_ChatOutbox_Dates",
                """
                "AvailableAt" >= "CreatedAt"
                AND
                ("ProcessedAt" IS NULL OR "ProcessedAt" >= "CreatedAt")
                AND
                ("FailedAt" IS NULL OR "FailedAt" >= "CreatedAt")
                AND
                ("SignalRProcessedAt" IS NULL OR "SignalRProcessedAt" >= "CreatedAt")
                AND
                ("NotificationsProcessedAt" IS NULL OR "NotificationsProcessedAt" >= "CreatedAt")
                AND
                (
                    "ProcessedAt" IS NULL
                    OR
                    (
                        "ProcessedAt" >= "SignalRProcessedAt"
                        AND "ProcessedAt" >= "NotificationsProcessedAt"
                    )
                )
                """);
        });

        builder.HasKey(x => x.Id);

        builder.Property(x => x.Type)
            .HasConversion<int>()
            .IsRequired();

        builder.Property(x => x.DataJson)
            .HasColumnType("jsonb")
            .HasDefaultValueSql("'{}'::jsonb")
            .IsRequired();

        builder.Property(x => x.AttemptCount)
            .HasDefaultValue(0);

        builder.Property(x => x.LastError)
            .HasMaxLength(2000);

        builder.Property(x => x.CreatedAt)
            .IsRequired();

        builder.Property(x => x.AvailableAt)
            .IsRequired();

        builder.HasOne(x => x.Conversation)
            .WithMany()
            .HasForeignKey(x => x.ConversationId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.ChatMessage)
            .WithMany()
            .HasForeignKey(x => new
            {
                x.ConversationId,
                x.ChatMessageId
            })
            .HasPrincipalKey(x => new
            {
                x.ConversationId,
                x.Id
            })
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => new
        {
            x.AvailableAt,
            x.LockedUntil
        })
            .HasFilter(
                """
                "ProcessedAt" IS NULL
                AND "FailedAt" IS NULL
                """)
            .HasDatabaseName(
                "IX_ChatOutbox_Pending");

        builder.HasIndex(x => x.ProcessedAt)
            .HasFilter("\"ProcessedAt\" IS NOT NULL");

        builder.HasIndex(x => x.FailedAt)
            .HasFilter("\"FailedAt\" IS NOT NULL");

        builder.HasIndex(x => new
        {
            x.ConversationId,
            x.CreatedAt
        });

        builder.HasIndex(x => new
        {
            x.ConversationId,
            x.ChatMessageId
        });
    }
}