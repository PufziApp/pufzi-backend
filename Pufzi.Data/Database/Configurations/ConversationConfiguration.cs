using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Pufzi.Data.Database.Entities;

namespace Pufzi.Data.Database.Configurations;

public class ConversationConfiguration : IEntityTypeConfiguration<Conversation>
{
    public void Configure(
        EntityTypeBuilder<Conversation> builder)
    {
        builder.ToTable("Conversations", table =>
        {
            table.HasCheckConstraint(
                "CK_Conversations_Type",
                "\"Type\" IN (1, 2)");

            table.HasCheckConstraint(
                "CK_Conversations_Customer",
                """
                ("Type" = 1 AND "CustomerUserId" IS NOT NULL)
                OR
                ("Type" = 2 AND "CustomerUserId" IS NULL)
                """);

            table.HasCheckConstraint(
                "CK_Conversations_LastMessageSequence",
                "\"LastMessageSequence\" >= 0");

            table.HasCheckConstraint(
                "CK_Conversations_LastMessage",
                """
                ("LastMessageSequence" = 0 AND "LastMessageAt" IS NULL)
                OR
                ("LastMessageSequence" > 0 AND "LastMessageAt" IS NOT NULL)
                """);

            table.HasCheckConstraint(
                "CK_Conversations_Dates",
                """
                "UpdatedAt" >= "CreatedAt"
                AND
                ("LastMessageAt" IS NULL OR "LastMessageAt" >= "CreatedAt")
                """);
        });

        builder.HasKey(x => x.Id);

        builder.Property(x => x.Type)
            .HasConversion<int>()
            .IsRequired();

        builder.Property(x => x.LastMessageSequence)
            .HasDefaultValue(0L)
            .IsConcurrencyToken();

        builder.Property(x => x.CreatedAt)
            .IsRequired();

        builder.Property(x => x.UpdatedAt)
            .IsRequired();

        builder.HasOne(x => x.Business)
            .WithMany()
            .HasForeignKey(x => x.BusinessId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.CustomerUser)
            .WithMany()
            .HasForeignKey(x => x.CustomerUserId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => new
        {
            x.BusinessId,
            x.CustomerUserId
        })
            .IsUnique()
            .HasFilter("\"Type\" = 1");

        builder.HasIndex(x => x.BusinessId)
            .IsUnique()
            .HasFilter("\"Type\" = 2")
            .HasDatabaseName("UX_Conversations_BusinessTeam");

        builder.HasIndex(x => new
        {
            x.BusinessId,
            x.LastMessageAt,
            x.Id
        });

        builder.HasIndex(x => new
        {
            x.CustomerUserId,
            x.LastMessageAt,
            x.Id
        });
    }
}