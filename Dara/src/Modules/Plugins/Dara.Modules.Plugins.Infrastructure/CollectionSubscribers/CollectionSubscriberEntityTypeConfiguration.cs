using Dara.BuildingBlocks.Infrastructure.Common.Extensions;
using Dara.Modules.Plugins.Domain.CollectionSubscribers;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Dara.Modules.Plugins.Infrastructure.CollectionSubscribers;

public class CollectionSubscriberEntityTypeConfiguration : IEntityTypeConfiguration<CollectionSubscriber>
{
    public void Configure(EntityTypeBuilder<CollectionSubscriber> builder)
    {
        builder.ToTable(CollectionSubscriber.DbTableName);

        builder.HasKey(s => s.Id);

        builder.Property(s => s.Subscriptions)
            .HasField("_subscriptions")
            .UsePropertyAccessMode(PropertyAccessMode.Field)
            .HasJsonConversion();
    }
}
