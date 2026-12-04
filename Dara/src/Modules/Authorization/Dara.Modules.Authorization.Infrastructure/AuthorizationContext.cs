using Dara.BuildingBlocks.Infrastructure.DataAccess;
using Dara.Modules.Authorization.Domain.RelationTuples;
using Dara.Modules.Authorization.Domain.RoleAssignments;
using Dara.Modules.Authorization.Domain.Schema;
using Microsoft.EntityFrameworkCore;

namespace Dara.Modules.Authorization.Infrastructure;

// the stored schema with its paths (written only by Dara.MigrationService), the relation tuples the modules publish
// and the additional roles (ADR-0035)
public class AuthorizationContext : ModuleContextBase
{
    public DbSet<AuthorizationSchema> Schemas { get; set; }
    public DbSet<RelationTuple> RelationTuples { get; set; }
    public DbSet<RoleAssignment> RoleAssignments { get; set; }

    public AuthorizationContext(DbContextOptions options) : base(options)
    {

    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AuthorizationContext).Assembly);

        base.OnModelCreating(modelBuilder);
    }
}
