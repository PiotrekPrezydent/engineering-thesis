using Dara.BuildingBlocks.Infrastructure.DataAccess;
using Dara.Modules.Authorization.Domain.RelationTuples;
using Dara.Modules.Authorization.Infrastructure.Persistence.Schema;
using Dara.Modules.Authorization.Infrastructure.RelationTuples;
using Microsoft.EntityFrameworkCore;

namespace Dara.Modules.Authorization.Infrastructure.Persistence;

// the relation tuples and the access schema that gives them a meaning; the migration service writes the schema
public class AuthorizationContext : ModuleContextBase
{
    public DbSet<RelationTuple> RelationTuples { get; set; }
    public DbSet<AppliedFact> AppliedFacts { get; set; }
    public DbSet<AccessResourceRow> AccessResources { get; set; }
    public DbSet<AccessRelationRow> AccessRelations { get; set; }
    public DbSet<AccessPermissionRow> AccessPermissions { get; set; }
    public DbSet<AccessSchemaStateRow> AccessSchemaState { get; set; }

    public AuthorizationContext(DbContextOptions options) : base(options)
    {

    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AuthorizationContext).Assembly);

        base.OnModelCreating(modelBuilder);
    }
}
