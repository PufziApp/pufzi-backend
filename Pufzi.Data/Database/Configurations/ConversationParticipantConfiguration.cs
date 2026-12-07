using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Pufzi.Data.Database.Entities;

namespace Pufzi.Data.Database.Configurations;

public class ConversationParticipantConfiguration : IEntityTypeConfiguration<ConversationParticipant>
{
    public void Configure(
        EntityTypeBuilder<ConversationParticipant> builder)
    {
        builder.ToTable("ConversationParticipants", table =>
        {
            table.HasCheckConstraint(
                "CK_ConversationParticipants_Type",
                "\"Type\" IN (1, 2)");

            table.HasCheckConstraint(
                "CK_ConversationParticipants_Membership",
                """
                ("Type" = 1 AND "BusinessMembershipId" IS NULL)
                OR
                ("Type" = 2 AND "BusinessMembershipId" IS NOT NULL)
                """);

            table.HasCheckConstraint(
                "CK_ConversationParticipants_VisibleFromSequence",
                "\"VisibleFromSequence\" >= 1");

            table.HasCheckConstraint(
                "CK_ConversationParticipants_LastReadSequence",
                """
                "LastReadSequence" >= 0
                AND
                "LastReadSequence" >= "VisibleFromSequence" - 1
                """);

            table.HasCheckConstraint(
                "CK_ConversationParticipants_ActiveState",
                """
                ("IsActive" = TRUE AND "LeftAt" IS NULL)
                OR
                ("IsActive" = FALSE AND "LeftAt" IS NOT NULL)
                """);

            table.HasCheckConstraint(
                "CK_ConversationParticipants_Dates",
                """
                "UpdatedAt" >= "JoinedAt"
                AND
                ("LeftAt" IS NULL OR "LeftAt" >= "JoinedAt")
                AND
                ("LastReadAt" IS NULL OR "LastReadAt" >= "JoinedAt")
                """);
        });

        builder.HasKey(x => x.Id);

        builder.Property(x => x.Type)
            .HasConversion<int>()
            .IsRequired();

        builder.Property(x => x.IsActive)
            .HasDefaultValue(true);

        builder.Property(x => x.IsMuted)
            .HasDefaultValue(false);

        builder.Property(x => x.IsArchived)
            .HasDefaultValue(false);

        builder.Property(x => x.VisibleFromSequence)
            .HasDefaultValue(1L);

        builder.Property(x => x.LastReadSequence)
            .HasDefaultValue(0L)
            .IsConcurrencyToken();

        builder.Property(x => x.JoinedAt)
            .IsRequired();

        builder.Property(x => x.UpdatedAt)
            .IsRequired();

        builder.HasOne(x => x.Conversation)
            .WithMany(x => x.Participants)
            .HasForeignKey(x => x.ConversationId)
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
            x.ConversationId,
            x.UserId
        })
            .IsUnique()
            .HasFilter("\"Type\" = 1")
            .HasDatabaseName(
                "UX_ConversationParticipants_Customer");

        builder.HasIndex(x => new
        {
            x.ConversationId,
            x.BusinessMembershipId
        })
            .IsUnique()
            .HasFilter("\"Type\" = 2")
            .HasDatabaseName(
                "UX_ConversationParticipants_BusinessMember");

        builder.HasIndex(x => new
        {
            x.UserId,
            x.IsActive,
            x.IsArchived
        });

        builder.HasIndex(x => new
        {
            x.ConversationId,
            x.IsActive
        });

        builder.HasIndex(x => new
        {
            x.BusinessMembershipId,
            x.IsActive
        });
    }
}