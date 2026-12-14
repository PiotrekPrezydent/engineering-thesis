using Dara.MigrationService.Persistence;
using Dara.Modules.Groups.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore.Design;

namespace Dara.MigrationService.DesignTime;

// the context of Groups for dotnet ef, one context for the groups and the agent runs (IdentityContextFactory says how
// to add a migration)
public sealed class GroupsContextFactory : IDesignTimeDbContextFactory<GroupsContext>
{
    public GroupsContext CreateDbContext(string[] args) => new(MigrationDatabases.DesignTimeOptions("Groups"));
}
