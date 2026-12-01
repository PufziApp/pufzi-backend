using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Pufzi.Data.Database.Entities;

namespace Pufzi.Data.Database.Configurations;

public sealed class NotificationEventConfiguration
    : IEntityTypeConfiguration<NotificationEvent>
{
    public void Configure(
        EntityTypeBuilder<NotificationEvent> builder)
    {
        builder.ToTable("NotificationEvents");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.UserId)
            .IsRequired();

        builder.Property(x => x.NotificationId)
            .IsRequired();

        builder.Property(x => x.IdempotencyKey)
            .HasMaxLength(250)
            .IsRequired();

        builder.Property(x => x.CreatedAt)
            .IsRequired();

        builder.HasIndex(x => new
        {
            x.UserId,
            x.IdempotencyKey
        })
        .IsUnique();

        builder.HasIndex(x => x.CreatedAt);

        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(x => x.UserId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}