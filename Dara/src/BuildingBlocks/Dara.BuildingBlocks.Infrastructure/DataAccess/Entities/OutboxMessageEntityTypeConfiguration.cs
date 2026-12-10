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
    }
}