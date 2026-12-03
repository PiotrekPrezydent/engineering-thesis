using Dara.BuildingBlocks.Infrastructure.Configuration.DataAccess;
using Dara.Modules.Authorization.Infrastructure;
using Dara.Modules.Groups.Infrastructure;
using Dara.Modules.Identity.Infrastructure;
using Dara.Modules.Orchestration.Infrastructure;
using Dara.Modules.Plugins.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace Dara.MigrationService;

// the five module contexts on SQL Server, each on its own database Dara_<Module> (ModuleDatabases.ConnectionStringOf)
public sealed class ModuleContexts : IAsyncDisposable
{
    public IdentityContext Identity { get; }
    public AuthorizationContext Authorization { get; }
    public GroupsContext Groups { get; }
    public PluginsContext Plugins { get; }
    public OrchestrationContext Orchestration { get; }

    public IReadOnlyList<DbContext> All => [Identity, Authorization, Groups, Plugins, Orchestration];

    public ModuleContexts(IConfiguration configuration)
    {
        Identity = new IdentityContext(Options(configuration, "Identity"));
        Authorization = new AuthorizationContext(Options(configuration, "Authorization"));
        Groups = new GroupsContext(Options(configuration, "Groups"));
        Plugins = new PluginsContext(Options(configuration, "Plugins"));
        Orchestration = new OrchestrationContext(Options(configuration, "Orchestration"));
    }

    private static DbContextOptions Options(IConfiguration configuration, string module) =>
        ModuleDatabases.SqlServerOptions(ModuleDatabases.ConnectionStringOf(configuration, module)
            ?? throw new InvalidOperationException("No ConnectionStrings:Dara"));

    public async ValueTask DisposeAsync()
    {
        foreach (var context in All)
            await context.DisposeAsync();
    }
}
