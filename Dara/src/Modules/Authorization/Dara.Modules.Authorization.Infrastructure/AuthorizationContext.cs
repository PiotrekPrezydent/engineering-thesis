using Dara.BuildingBlocks.Infrastructure.DataAccess;
using Dara.Modules.Authorization.Domain.RelationTuples;
using Microsoft.EntityFrameworkCore;

namespace Dara.Modules.Authorization.Infrastructure;

// only the relation tuples the modules publish and the callers grant; the schema lives in the code of the modules
public class AuthorizationContext : ModuleContextBase
{
    public DbSet<RelationTuple> RelationTuples { get; set; }

    public AuthorizationContext(DbContextOptions options) : base(options)
    {

    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AuthorizationContext).Assembly);

        base.OnModelCreating(modelBuilder);
    }
}