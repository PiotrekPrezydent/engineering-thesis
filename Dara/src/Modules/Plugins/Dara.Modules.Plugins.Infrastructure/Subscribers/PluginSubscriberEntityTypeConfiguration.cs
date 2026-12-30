using Dara.BuildingBlocks.Infrastructure.Common.Extensions;
using Dara.Modules.Plugins.Domain.Subscribers;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Dara.Modules.Plugins.Infrastructure.Subscribers;

internal class PluginSubscriberEntityTypeConfiguration : IEntityTypeConfiguration<PluginSubscriber>
{
    public void Configure(EntityTypeBuilder<PluginSubscriber> builder)
    {
        builder.ToTable(PluginSubscriber.DbTableName);

        // the id of the client in identity
        builder.HasKey(s => s.Id);
        builder.Property(s => s.Id).ValueGeneratedNever();

        builder.Property(s => s.UserId).IsRequired();
        builder.HasIndex(s => s.UserId);

        builder.Property(s => s.HostsPlugins);
        builder.Property(s => s.IsRevoked);
    }
}
