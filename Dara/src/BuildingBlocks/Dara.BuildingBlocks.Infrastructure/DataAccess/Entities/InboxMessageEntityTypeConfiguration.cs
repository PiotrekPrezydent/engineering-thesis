using Dara.BuildingBlocks.Infrastructure.Messaging.Inbox;
using Dara.BuildingBlocks.Infrastructure.Messaging.Queue;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Dara.BuildingBlocks.Infrastructure.DataAccess.Entities;

public class InboxMessageEntityTypeConfiguration : IEntityTypeConfiguration<InboxMessage>
{
    public void Configure(EntityTypeBuilder<InboxMessage> builder)
    {
        builder.ToTable(nameof(InboxMessage)+"s");

        builder.HasKey(x => x.Id);
        builder.Property(x=>x.Id).ValueGeneratedNever();
        builder.Property(x => x.LastError).HasMaxLength(RetryableMessage.MaxErrorLength);
    }
}
