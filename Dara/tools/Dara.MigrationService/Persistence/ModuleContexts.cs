using Dara.BuildingBlocks.Infrastructure.Configuration.DataAccess;
using Dara.Modules.Authorization.Infrastructure.Persistence;
using Dara.Modules.Groups.Infrastructure.Persistence;
using Dara.Modules.Identity.Infrastructure.Persistence;
using Dara.Modules.Plugins.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Dara.MigrationService.Persistence;

// the four module contexts, each on its own database
public sealed class ModuleContexts : IAsyncDisposable
{
    public IdentityContext Identity { get; }
    public AuthorizationContext Authorization { get; }
    public GroupsContext Groups { get; }
    public PluginsContext Plugins { get; }

    public IReadOnlyList<DbContext> All => [Identity, Authorization, Groups, Plugins];

    // on SQL Server, in the databases Dara_<Module> (ModuleConnectionStrings.Of)
    public ModuleContexts(IConfiguration configuration)
        : this(module => MigrationDatabases.SqlServerOptions(ModuleConnectionStrings.Of(configuration, module)))
    {
    }

    // optionsOf: of the context of a module, by its name
    public ModuleContexts(Func<string, DbContextOptions> optionsOf)
    {
        Identity = new IdentityContext(optionsOf("Identity"));
        Authorization = new AuthorizationContext(optionsOf("Authorization"));
        Groups = new GroupsContext(optionsOf("Groups"));
        Plugins = new PluginsContext(optionsOf("Plugins"));
    }

    public async ValueTask DisposeAsync()
    {
        foreach (var context in All)
            await context.DisposeAsync();
    }
}
