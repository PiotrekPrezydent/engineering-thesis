using Dara.BuildingBlocks.Infrastructure.Configuration.DataAccess;
using Dara.Modules.Authorization.Infrastructure;
using Dara.Modules.Groups.Infrastructure;
using Dara.Modules.Identity.Infrastructure;
using Dara.Modules.Orchestration.Infrastructure;
using Dara.Modules.Plugins.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace Dara.Api.SystemTests.Persistence;

// the suite runs in memory, so this is the check that the SQL Server model of every module has its migration
// (TASK-ENG-063-D10): a change of the model without "dotnet ef migrations add" fails here; nothing connects; the migrations come from Dara.MigrationService (ModuleDatabases.MigrationsAssembly)
public class ModuleMigrationsTests
{
    public static TheoryData<string> Modules => ["Identity", "Authorization", "Groups", "Plugins", "Orchestration"];

    [Theory]
    [MemberData(nameof(Modules))]
    public void TheMigrationsOfTheModuleMatchItsModel(string module)
    {
        using var context = Create(module);

        Assert.NotEmpty(context.Database.GetMigrations());
        Assert.False(context.Database.HasPendingModelChanges(),
            $"the model of {module} changed without a migration; add one (see Dara.MigrationService/DesignTimeContexts.cs)");
    }

    private static DbContext Create(string module)
    {
        var options = ModuleDatabases.DesignTimeOptions(module);
        return module switch
        {
            "Identity" => new IdentityContext(options),
            "Authorization" => new AuthorizationContext(options),
            "Groups" => new GroupsContext(options),
            "Plugins" => new PluginsContext(options),
            "Orchestration" => new OrchestrationContext(options),
            _ => throw new ArgumentOutOfRangeException(nameof(module), module, null)
        };
    }
}
