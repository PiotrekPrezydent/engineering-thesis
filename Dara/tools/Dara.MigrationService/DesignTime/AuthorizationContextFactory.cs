using Dara.MigrationService.Persistence;
using Dara.Modules.Authorization.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore.Design;

namespace Dara.MigrationService.DesignTime;

// the context of Authorization for dotnet ef (IdentityContextFactory says how to add a migration)
public sealed class AuthorizationContextFactory : IDesignTimeDbContextFactory<AuthorizationContext>
{
    public AuthorizationContext CreateDbContext(string[] args) => new(MigrationDatabases.DesignTimeOptions("Authorization"));
}
