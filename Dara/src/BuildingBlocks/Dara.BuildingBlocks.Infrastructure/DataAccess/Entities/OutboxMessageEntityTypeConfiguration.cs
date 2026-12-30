using Dara.BuildingBlocks.Infrastructure.Messaging.Outbox;
using Dara.BuildingBlocks.Infrastructure.Messaging.Queue;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Dara.BuildingBlocks.Infrastructure.DataAccess.Entities;

public class OutboxMessageEntityTypeConfiguration : IEntityTypeConfiguration<OutboxMessage>
{
    public void Configure(EntityTypeBuilder<OutboxMessage> builder)
    {
        builder.ToTable(nameof(OutboxMessage)+"s");
        
        builder.HasKey(x => x.Id);
        builder.Property(x=>x.Id).ValueGeneratedNever();
        // an identity column that is not the key
        builder.Property(x => x.Sequence).ValueGeneratedOnAdd().UseIdentityColumn();
        builder.HasIndex(x => x.Sequence).IsUnique();
        builder.Property(x => x.LastError).HasMaxLength(RetryableMessage.MaxErrorLength);
        builder.Property(x => x.TraceParent).HasMaxLength(MessageTrace.MaxLength);

        // the worker and the health check read only the messages that wait, so the history does not slow them
        builder.HasIndex(x => new { x.ParkedAt, x.NextAttemptAt })
            .HasFilter("[ProcessedDate] IS NULL")
            .IncludeProperties(x => new { x.ProcessedDate, x.OccurredOn, x.Sequence, x.Attempts });
        // the processed messages by age, for their deletion
        builder.HasIndex(x => x.ProcessedDate).HasFilter("[ProcessedDate] IS NOT NULL");
    }
}