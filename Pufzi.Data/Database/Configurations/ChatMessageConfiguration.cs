using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Pufzi.Data.Database.Entities;

namespace Pufzi.Data.Database.Configurations;

public class ChatMessageConfiguration : IEntityTypeConfiguration<ChatMessage>
{
    public void Configure(
        EntityTypeBuilder<ChatMessage> builder)
    {
        builder.ToTable("ChatMessages", table =>
        {
            table.HasCheckConstraint(
                "CK_ChatMessages_SenderType",
                "\"SenderType\" IN (1, 2)");

            table.HasCheckConstraint(
                "CK_ChatMessages_SenderMembership",
                """
                ("SenderType" = 1 AND "SenderBusinessMembershipId" IS NULL)
                OR
                ("SenderType" = 2 AND "SenderBusinessMembershipId" IS NOT NULL)
                """);

            table.HasCheckConstraint(
                "CK_ChatMessages_Sequence",
                "\"Sequence\" > 0");

            table.HasCheckConstraint(
                "CK_ChatMessages_Version",
                "\"Version\" >= 1");

            table.HasCheckConstraint(
                "CK_ChatMessages_ClientMessageId",
                """
                "ClientMessageId" <>
                '00000000-0000-0000-0000-000000000000'::uuid
                """);

            table.HasCheckConstraint(
                "CK_ChatMessages_Content",
                """
                "Content" IS NULL
                OR
                char_length(btrim("Content")) > 0
                """);

            table.HasCheckConstraint(
                "CK_ChatMessages_DeletedContent",
                "\"DeletedAt\" IS NULL OR \"Content\" IS NULL");

            table.HasCheckConstraint(
                "CK_ChatMessages_ReplyToSelf",
                """
                "ReplyToMessageId" IS NULL
                OR
                "ReplyToMessageId" <> "Id"
                """);

            table.HasCheckConstraint(
                "CK_ChatMessages_Dates",
                """
                ("EditedAt" IS NULL OR "EditedAt" >= "CreatedAt")
                AND
                ("DeletedAt" IS NULL OR "DeletedAt" >= "CreatedAt")
                AND
                (
                    "DeletedAt" IS NULL
                    OR "EditedAt" IS NULL
                    OR "DeletedAt" >= "EditedAt"
                )
                """);
        });

        builder.HasKey(x => x.Id);

        builder.HasAlternateKey(x => new
        {
            x.ConversationId,
            x.Id
        });

        builder.Property(x => x.SenderType)
            .HasConversion<int>()
            .IsRequired();

        builder.Property(x => x.Content)
            .HasMaxLength(10000);

        builder.Property(x => x.Version)
            .HasDefaultValue(1L)
            .IsConcurrencyToken();

        builder.Property(x => x.CreatedAt)
            .IsRequired();

        builder.HasOne(x => x.Conversation)
            .WithMany(x => x.Messages)
            .HasForeignKey(x => x.ConversationId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(x => x.SenderUser)
            .WithMany()
            .HasForeignKey(x => x.SenderUserId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.SenderBusinessMembership)
            .WithMany()
            .HasForeignKey(x => x.SenderBusinessMembershipId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.ReplyToMessage)
            .WithMany()
            .HasForeignKey(x => new
            {
                x.ConversationId,
                x.ReplyToMessageId
            })
            .HasPrincipalKey(x => new
            {
                x.ConversationId,
                x.Id
            })
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => new
        {
            x.ConversationId,
            x.Sequence
        })
            .IsUnique();

        builder.HasIndex(x => new
        {
            x.ConversationId,
            x.SenderUserId,
            x.ClientMessageId
        })
            .IsUnique()
            .HasFilter("\"SenderType\" = 1")
            .HasDatabaseName(
                "UX_ChatMessages_Customer_ClientMessageId");

        builder.HasIndex(x => new
        {
            x.ConversationId,
            x.SenderBusinessMembershipId,
            x.ClientMessageId
        })
            .IsUnique()
            .HasFilter("\"SenderType\" = 2")
            .HasDatabaseName(
                "UX_ChatMessages_Member_ClientMessageId");

        builder.HasIndex(x => new
        {
            x.SenderUserId,
            x.CreatedAt
        });

        builder.HasIndex(x => new
        {
            x.SenderBusinessMembershipId,
            x.CreatedAt
        });
    }
}