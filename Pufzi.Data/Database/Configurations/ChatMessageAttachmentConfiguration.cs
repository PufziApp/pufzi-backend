using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Pufzi.Data.Database.Entities;

namespace Pufzi.Data.Database.Configurations;

public class ChatMessageAttachmentConfiguration : IEntityTypeConfiguration<ChatMessageAttachment>
{
    public void Configure(
        EntityTypeBuilder<ChatMessageAttachment> builder)
    {
        builder.ToTable("ChatMessageAttachments", table =>
        {
            table.HasCheckConstraint(
                "CK_ChatMessageAttachments_Type",
                "\"Type\" IN (1, 2)");

            table.HasCheckConstraint(
                "CK_ChatMessageAttachments_Status",
                "\"Status\" IN (1, 2, 3, 4, 5)");

            table.HasCheckConstraint(
                "CK_ChatMessageAttachments_UploadedByType",
                "\"UploadedByType\" IN (1, 2)");

            table.HasCheckConstraint(
                "CK_ChatMessageAttachments_Membership",
                """
                ("UploadedByType" = 1 AND "UploadedByBusinessMembershipId" IS NULL)
                OR
                ("UploadedByType" = 2 AND "UploadedByBusinessMembershipId" IS NOT NULL)
                """);

            table.HasCheckConstraint(
                "CK_ChatMessageAttachments_SizeBytes",
                "\"SizeBytes\" > 0");

            table.HasCheckConstraint(
                "CK_ChatMessageAttachments_OriginalFileName",
                "char_length(btrim(\"OriginalFileName\")) > 0");

            table.HasCheckConstraint(
                "CK_ChatMessageAttachments_BlobName",
                "char_length(btrim(\"BlobName\")) > 0");

            table.HasCheckConstraint(
                "CK_ChatMessageAttachments_Sha256Hash",
                """
                "Sha256Hash" IS NULL
                OR
                "Sha256Hash" ~ '^[0-9a-fA-F]{64}$'
                """);

            table.HasCheckConstraint(
                "CK_ChatMessageAttachments_UploadState",
                """
                "Status" NOT IN (2, 3)
                OR
                "UploadedAt" IS NOT NULL
                """);

            table.HasCheckConstraint(
                "CK_ChatMessageAttachments_ReadyState",
                """
                "Status" <> 3
                OR
                (
                    "UploadedAt" IS NOT NULL
                    AND "ValidatedAt" IS NOT NULL
                    AND "Sha256Hash" IS NOT NULL
                )
                """);

            table.HasCheckConstraint(
                "CK_ChatMessageAttachments_MessageState",
                """
                "ChatMessageId" IS NULL
                OR
                "Status" IN (3, 5)
                """);

            table.HasCheckConstraint(
                "CK_ChatMessageAttachments_Expiration",
                """
                (
                    "ChatMessageId" IS NOT NULL
                    AND "ExpiresAt" IS NULL
                )
                OR
                (
                    "ChatMessageId" IS NULL
                    AND
                    ("ExpiresAt" IS NOT NULL OR "Status" = 5)
                )
                """);

            table.HasCheckConstraint(
                "CK_ChatMessageAttachments_DeletedState",
                """
                ("Status" = 5 AND "DeletedAt" IS NOT NULL)
                OR
                ("Status" <> 5 AND "DeletedAt" IS NULL)
                """);

            table.HasCheckConstraint(
                "CK_ChatMessageAttachments_BlobDeletedState",
                """
                "BlobDeletedAt" IS NULL
                OR
                (
                    "Status" = 5
                    AND "DeletedAt" IS NOT NULL
                    AND "BlobDeletedAt" >= "DeletedAt"
                )
                """);

            table.HasCheckConstraint(
                "CK_ChatMessageAttachments_Dates",
                """
                "UpdatedAt" >= "CreatedAt"
                AND
                ("UploadedAt" IS NULL OR "UploadedAt" >= "CreatedAt")
                AND
                (
                    "ValidatedAt" IS NULL
                    OR
                    (
                        "UploadedAt" IS NOT NULL
                        AND "ValidatedAt" >= "UploadedAt"
                    )
                )
                AND
                ("DeletedAt" IS NULL OR "DeletedAt" >= "CreatedAt")
                AND
                ("ExpiresAt" IS NULL OR "ExpiresAt" >= "CreatedAt")
                """);
        });

        builder.HasKey(x => x.Id);

        builder.Property(x => x.Type)
            .HasConversion<int>()
            .IsRequired();

        builder.Property(x => x.Status)
            .HasConversion<int>()
            .HasDefaultValue(
                Pufzi.Data.Database.Enums
                    .ChatAttachmentStatus.PendingUpload)
            .IsConcurrencyToken()
            .IsRequired();

        builder.Property(x => x.UploadedByType)
            .HasConversion<int>()
            .IsRequired();

        builder.Property(x => x.OriginalFileName)
            .HasMaxLength(255)
            .IsRequired();

        builder.Property(x => x.BlobName)
            .HasMaxLength(1024)
            .IsRequired();

        builder.Property(x => x.ContentType)
            .HasMaxLength(150)
            .IsRequired();

        builder.Property(x => x.Sha256Hash)
            .HasMaxLength(64);

        builder.Property(x => x.RejectionReason)
            .HasMaxLength(500);

        builder.Property(x => x.CreatedAt)
            .IsRequired();

        builder.Property(x => x.UpdatedAt)
            .IsRequired();

        builder.HasOne(x => x.Conversation)
            .WithMany()
            .HasForeignKey(x => x.ConversationId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.ChatMessage)
            .WithMany(x => x.Attachments)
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

        builder.HasOne(x => x.UploadedByUser)
            .WithMany()
            .HasForeignKey(x => x.UploadedByUserId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.UploadedByBusinessMembership)
            .WithMany()
            .HasForeignKey(x => x.UploadedByBusinessMembershipId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => x.BlobName)
            .IsUnique();

        builder.HasIndex(x => new
        {
            x.ConversationId,
            x.ChatMessageId
        });

        builder.HasIndex(x => new
        {
            x.UploadedByUserId,
            x.Status,
            x.CreatedAt
        });

        builder.HasIndex(x => x.ExpiresAt)
            .HasFilter(
                """
                "ChatMessageId" IS NULL
                AND "Status" <> 5
                AND "ExpiresAt" IS NOT NULL
                """)
            .HasDatabaseName(
                "IX_ChatMessageAttachments_PendingExpiration");

        builder.HasIndex(x => x.DeletedAt)
            .HasFilter(
                """
                "Status" = 5
                AND "BlobDeletedAt" IS NULL
                """)
            .HasDatabaseName(
                "IX_ChatMessageAttachments_PendingBlobDeletion");
    }
}