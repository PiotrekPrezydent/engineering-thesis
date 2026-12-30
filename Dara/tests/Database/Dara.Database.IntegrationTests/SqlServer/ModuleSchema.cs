using Dara.MigrationService.Persistence;
using Dara.Modules.Authorization.Infrastructure.Persistence;
using Dara.Modules.Groups.Infrastructure.Persistence;
using Dara.Modules.Identity.Infrastructure.Persistence;
using Dara.Modules.Plugins.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Dara.Database.IntegrationTests.SqlServer;

// a module with a database: the name of its connection string and its context with the migrations
public sealed class ModuleSchema
{
    public static readonly ModuleSchema Identity = new("Identity", options => new IdentityContext(options));
    public static readonly ModuleSchema Authorization = new("Authorization", options => new AuthorizationContext(options));
    public static readonly ModuleSchema Groups = new("Groups", options => new GroupsContext(options));
    public static readonly ModuleSchema Plugins = new("Plugins", options => new PluginsContext(options));

    private readonly Func<DbContextOptions, DbContext> _newContext;

    private ModuleSchema(string name, Func<DbContextOptions, DbContext> newContext)
    {
        Name = name;
        _newContext = newContext;
    }

    public string Name { get; }

    public static ModuleSchema Of(string name) => new[] { Identity, Authorization, Groups, Plugins }.Single(m => m.Name == name);

    public DbContext NewContext(string connectionString) => _newContext(MigrationDatabases.SqlServerOptions(connectionString));
}
