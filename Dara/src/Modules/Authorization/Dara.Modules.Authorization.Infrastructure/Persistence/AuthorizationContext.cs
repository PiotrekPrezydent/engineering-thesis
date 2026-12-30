using Dara.BuildingBlocks.Infrastructure.DataAccess;
using Dara.Modules.Authorization.Domain.RelationTuples;
using Dara.Modules.Authorization.Infrastructure.RelationTuples;
using Microsoft.EntityFrameworkCore;

namespace Dara.Modules.Authorization.Infrastructure.Persistence;

// only the relation tuples and the objects that have none any more; the relation graph that gives them a meaning is in memory
public class AuthorizationContext : ModuleContextBase
{
    public DbSet<RelationTuple> RelationTuples { get; set; }
    public DbSet<RemovedObject> RemovedObjects { get; set; }

    public AuthorizationContext(DbContextOptions options) : base(options)
    {

    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AuthorizationContext).Assembly);

        base.OnModelCreating(modelBuilder);
    }
}
