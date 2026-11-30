using Dara.Server.BuildingBlocks.Infrastructure.Common.Extensions;
using Dara.Server.Modules.Plugins.Domain.ClientPluginRegistries;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Dara.Server.Modules.Plugins.Infrastructure.ClientPluginRegistries;

// registered plugins are owned rows, so the clients of a removed plugin can be found by a query
public class ClientPluginRegistryEntityTypeConfiguration : IEntityTypeConfiguration<ClientPluginRegistry>
{
    public void Configure(EntityTypeBuilder<ClientPluginRegistry> builder)
    {
        builder.ToTable(ClientPluginRegistry.DbTableName);

        builder.HasKey(r => r.Id);
        builder.HasIndex(r => r.OwnerId);

        builder.OwnsMany(r => r.Plugins, plugin =>
        {
            plugin.ToTable("RegisteredPlugins");
            plugin.WithOwner().HasForeignKey("ClientPluginRegistryId");
            plugin.HasKey("ClientPluginRegistryId", nameof(RegisteredPlugin.PluginId));
            plugin.HasIndex(p => p.PluginId);
        });
        builder.Navigation(r => r.Plugins)
            .HasField("_plugins")
            .UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}
