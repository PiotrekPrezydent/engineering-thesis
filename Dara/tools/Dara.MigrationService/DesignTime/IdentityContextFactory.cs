using Dara.MigrationService.Persistence;
using Dara.Modules.Identity.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore.Design;

namespace Dara.MigrationService.DesignTime;

// the module contexts for dotnet ef: the modules build their own containers, so the tools get each context from a
// factory of this folder, on SQL Server without a connection; the migrations of every module live in this project,
// Migrations/<M>/ (namespace Dara.MigrationService.Migrations.<M>); a new migration of a module (from the folder Dara):
//   dotnet ef migrations add <Name> --project tools/Dara.MigrationService --context <M>Context
//     --output-dir Migrations/<M> --namespace Dara.MigrationService.Migrations.<M>
public sealed class IdentityContextFactory : IDesignTimeDbContextFactory<IdentityContext>
{
    public IdentityContext CreateDbContext(string[] args) => new(MigrationDatabases.DesignTimeOptions("Identity"));
}
