using Dara.Server.BuildingBlocks.Infrastructure.DataAccess;
using Dara.Server.Modules.Plugins.Domain.ClientPluginRegistries;
using Dara.Server.Modules.Plugins.Domain.CollectionSubscribers;
using Dara.Server.Modules.Plugins.Domain.PluginCollections;
using Dara.Server.Modules.Plugins.Domain.PluginInstallations;
using Dara.Server.Modules.Plugins.Domain.Plugins;
using Microsoft.EntityFrameworkCore;

namespace Dara.Server.Modules.Plugins.Infrastructure;

public class PluginsContext : ModuleContextBase
{
    public DbSet<PluginCollection> PluginCollections { get; set; }

    public DbSet<Plugin> Plugins { get; set; }

    public DbSet<CollectionSubscriber> CollectionSubscribers { get; set; }

    public DbSet<ClientPluginRegistry> ClientPluginRegistries { get; set; }

    public DbSet<PluginInstallation> PluginInstallations { get; set; }

    public PluginsContext(DbContextOptions options) : base(options)
    {
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(PluginsContext).Assembly);

        base.OnModelCreating(modelBuilder);
    }
}
