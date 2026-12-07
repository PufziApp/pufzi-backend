using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Pufzi.Data.Database.Entities;

namespace Pufzi.Data.Database.Configurations;

public class ChatMessageReactionConfiguration : IEntityTypeConfiguration<ChatMessageReaction>
{
    public void Configure(
        EntityTypeBuilder<ChatMessageReaction> builder)
    {
        builder.ToTable("ChatMessageReactions", table =>
        {
            table.HasCheckConstraint(
                "CK_ChatMessageReactions_ParticipantType",
                "\"ParticipantType\" IN (1, 2)");

            table.HasCheckConstraint(
                "CK_ChatMessageReactions_Membership",
                """
                ("ParticipantType" = 1 AND "BusinessMembershipId" IS NULL)
                OR
                ("ParticipantType" = 2 AND "BusinessMembershipId" IS NOT NULL)
                """);

            table.HasCheckConstraint(
                "CK_ChatMessageReactions_Emoji",
                "char_length(btrim(\"Emoji\")) > 0");

            table.HasCheckConstraint(
                "CK_ChatMessageReactions_Dates",
                "\"UpdatedAt\" >= \"CreatedAt\"");
        });

        builder.HasKey(x => x.Id);

        builder.Property(x => x.ParticipantType)
            .HasConversion<int>()
            .IsRequired();

        builder.Property(x => x.Emoji)
            .HasMaxLength(64)
            .IsRequired();

        builder.Property(x => x.CreatedAt)
            .IsRequired();

        builder.Property(x => x.UpdatedAt)
            .IsRequired();

        builder.HasOne(x => x.ChatMessage)
            .WithMany(x => x.Reactions)
            .HasForeignKey(x => x.ChatMessageId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(x => x.User)
            .WithMany()
            .HasForeignKey(x => x.UserId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.BusinessMembership)
            .WithMany()
            .HasForeignKey(x => x.BusinessMembershipId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => new
        {
            x.ChatMessageId,
            x.UserId
        })
            .IsUnique()
            .HasFilter("\"ParticipantType\" = 1")
            .HasDatabaseName(
                "UX_ChatMessageReactions_Customer");

        builder.HasIndex(x => new
        {
            x.ChatMessageId,
            x.BusinessMembershipId
        })
            .IsUnique()
            .HasFilter("\"ParticipantType\" = 2")
            .HasDatabaseName(
                "UX_ChatMessageReactions_BusinessMember");

        builder.HasIndex(x => new
        {
            x.ChatMessageId,
            x.Emoji
        });
    }
}