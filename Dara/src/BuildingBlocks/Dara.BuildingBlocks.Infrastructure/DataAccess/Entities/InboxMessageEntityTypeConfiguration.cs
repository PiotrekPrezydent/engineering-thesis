using Dara.BuildingBlocks.Infrastructure.Messaging.Inbox;
using Dara.BuildingBlocks.Infrastructure.Messaging.Queue;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Dara.BuildingBlocks.Infrastructure.DataAccess.Entities;

public class InboxMessageEntityTypeConfiguration : IEntityTypeConfiguration<InboxMessage>
{
    public void Configure(EntityTypeBuilder<InboxMessage> builder)
    {
        builder.ToTable(nameof(InboxMessage) + "s");

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedNever();
        builder.Property(x => x.LastError).HasMaxLength(RetryableMessage.MaxErrorLength);
        builder.Property(x => x.TraceParent).HasMaxLength(MessageTrace.MaxLength);

        // the worker and the health check read only the messages that wait, so the history does not slow them
        builder.HasIndex(x => new { x.ParkedAt, x.NextAttemptAt })
            .HasFilter("[ProcessedDate] IS NULL")
            .IncludeProperties(x => new { x.ProcessedDate, x.OccurredOn, x.Attempts });
        // the processed messages by age, for their deletion
        builder.HasIndex(x => x.ProcessedDate).HasFilter("[ProcessedDate] IS NOT NULL");
    }
}
