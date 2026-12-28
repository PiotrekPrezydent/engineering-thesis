using Dara.BuildingBlocks.Infrastructure.DataAccess;
using Dara.Modules.Plugins.Domain.FileStorageServers;
using Dara.Modules.Plugins.Domain.PluginInstallations;
using Dara.Modules.Plugins.Domain.Plugins;
using Dara.Modules.Plugins.Domain.StorageServerScans;
using Dara.Modules.Plugins.Domain.Subscribers;
using Microsoft.EntityFrameworkCore;

namespace Dara.Modules.Plugins.Infrastructure.Persistence;

public class PluginsContext : ModuleContextBase
{
    public DbSet<FileStorageServer> FileStorageServers { get; set; }

    public DbSet<StorageServerScan> StorageServerScans { get; set; }

    public DbSet<Plugin> Plugins { get; set; }

    public DbSet<PluginInstallation> PluginInstallations { get; set; }

    public DbSet<PluginSubscriber> PluginSubscribers { get; set; }

    public PluginsContext(DbContextOptions options) : base(options)
    {
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(PluginsContext).Assembly);

        base.OnModelCreating(modelBuilder);
    }
}
