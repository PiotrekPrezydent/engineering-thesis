using Dara.MigrationService.Persistence;
using Dara.Modules.Plugins.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore.Design;

namespace Dara.MigrationService.DesignTime;

// the context of Plugins for dotnet ef (IdentityContextFactory says how to add a migration)
public sealed class PluginsContextFactory : IDesignTimeDbContextFactory<PluginsContext>
{
    public PluginsContext CreateDbContext(string[] args) => new(MigrationDatabases.DesignTimeOptions("Plugins"));
}
