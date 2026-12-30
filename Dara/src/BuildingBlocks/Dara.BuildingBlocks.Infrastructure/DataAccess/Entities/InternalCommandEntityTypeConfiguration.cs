using Dara.BuildingBlocks.Infrastructure.Messaging.InternalCommands;
using Dara.BuildingBlocks.Infrastructure.Messaging.Queue;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Dara.BuildingBlocks.Infrastructure.DataAccess.Entities;

public class InternalCommandEntityTypeConfiguration : IEntityTypeConfiguration<InternalCommand>
{
    public void Configure(EntityTypeBuilder<InternalCommand> builder)
    {
        builder.ToTable(nameof(InternalCommand) + "s");

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedNever();

        builder.Property(x => x.Type).IsRequired();
        builder.Property(x => x.Data).IsRequired();
        builder.Property(x => x.LastError).HasMaxLength(RetryableMessage.MaxErrorLength);
        builder.Property(x => x.TraceParent).HasMaxLength(MessageTrace.MaxLength);

        // the worker and the health check read only the commands that wait, so the history does not slow them; the
        // worker takes the oldest first
        builder.HasIndex(x => new { x.ParkedAt, x.EnqueuedAt })
            .HasFilter("[ProcessedDate] IS NULL")
            .IncludeProperties(x => new { x.ProcessedDate, x.NextAttemptAt, x.Attempts });
        // the processed commands by age, for their deletion
        builder.HasIndex(x => x.ProcessedDate).HasFilter("[ProcessedDate] IS NOT NULL");
    }
}
