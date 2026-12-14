using Dara.BuildingBlocks.Infrastructure.Configuration.DataAccess;
using Dara.Modules.Authorization.Infrastructure.Persistence;
using Dara.Modules.Groups.Infrastructure.Persistence;
using Dara.Modules.Identity.Infrastructure.Persistence;
using Dara.Modules.Plugins.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Dara.MigrationService.Persistence;

// the four module contexts on SQL Server, each on its own database Dara_<Module> (ModuleConnectionStrings.Of)
public sealed class ModuleContexts : IAsyncDisposable
{
    public IdentityContext Identity { get; }
    public AuthorizationContext Authorization { get; }
    public GroupsContext Groups { get; }
    public PluginsContext Plugins { get; }

    public IReadOnlyList<DbContext> All => [Identity, Authorization, Groups, Plugins];

    public ModuleContexts(IConfiguration configuration)
    {
        Identity = new IdentityContext(Options(configuration, "Identity"));
        Authorization = new AuthorizationContext(Options(configuration, "Authorization"));
        Groups = new GroupsContext(Options(configuration, "Groups"));
        Plugins = new PluginsContext(Options(configuration, "Plugins"));
    }

    private static DbContextOptions Options(IConfiguration configuration, string module) =>
        MigrationDatabases.SqlServerOptions(ModuleConnectionStrings.Of(configuration, module)
            ?? throw new InvalidOperationException("No ConnectionStrings:Dara"));

    public async ValueTask DisposeAsync()
    {
        foreach (var context in All)
            await context.DisposeAsync();
    }
}
