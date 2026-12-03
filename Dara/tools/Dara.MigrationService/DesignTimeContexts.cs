using Dara.BuildingBlocks.Infrastructure.Configuration.DataAccess;
using Dara.Modules.Authorization.Infrastructure;
using Dara.Modules.Groups.Infrastructure;
using Dara.Modules.Identity.Infrastructure;
using Dara.Modules.Orchestration.Infrastructure;
using Dara.Modules.Plugins.Infrastructure;
using Microsoft.EntityFrameworkCore.Design;

namespace Dara.MigrationService;

// the module contexts for dotnet ef: the modules build their own containers, so the tools get each context here, on
// SQL Server without a connection; the migrations of every module live in this project, Migrations/<M>/ (namespace
// Dara.MigrationService.Migrations.<M>); a new migration of a module (from the folder Dara):
//   dotnet ef migrations add <Name> --project tools/Dara.MigrationService --context <M>Context
//     --output-dir Migrations/<M> --namespace Dara.MigrationService.Migrations.<M>
public sealed class IdentityContextFactory : IDesignTimeDbContextFactory<IdentityContext>
{
    public IdentityContext CreateDbContext(string[] args) => new(ModuleDatabases.DesignTimeOptions("Identity"));
}

public sealed class AuthorizationContextFactory : IDesignTimeDbContextFactory<AuthorizationContext>
{
    public AuthorizationContext CreateDbContext(string[] args) => new(ModuleDatabases.DesignTimeOptions("Authorization"));
}

public sealed class GroupsContextFactory : IDesignTimeDbContextFactory<GroupsContext>
{
    public GroupsContext CreateDbContext(string[] args) => new(ModuleDatabases.DesignTimeOptions("Groups"));
}

public sealed class PluginsContextFactory : IDesignTimeDbContextFactory<PluginsContext>
{
    public PluginsContext CreateDbContext(string[] args) => new(ModuleDatabases.DesignTimeOptions("Plugins"));
}

public sealed class OrchestrationContextFactory : IDesignTimeDbContextFactory<OrchestrationContext>
{
    public OrchestrationContext CreateDbContext(string[] args) => new(ModuleDatabases.DesignTimeOptions("Orchestration"));
}
