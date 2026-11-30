using Dara.Server.BuildingBlocks.Infrastructure.Common.Extensions;
using Dara.Server.Modules.Plugins.Domain.PluginCollections;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Dara.Server.Modules.Plugins.Infrastructure.PluginCollections;

public class PluginCollectionEntityTypeConfiguration : IEntityTypeConfiguration<PluginCollection>
{
    public void Configure(EntityTypeBuilder<PluginCollection> builder)
    {
        builder.ToTable(PluginCollection.DbTableName);

        builder.HasKey(c => c.Id);
        builder.HasIndex(c => c.IsDefault);
    }
}
