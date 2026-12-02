using Dara.BuildingBlocks.Infrastructure.DataAccess;
using Dara.Modules.Orchestration.Domain.AgentRuns;
using Dara.Modules.Orchestration.Domain.Groups;
using Dara.Modules.Orchestration.Domain.Participants;
using Microsoft.EntityFrameworkCore;

namespace Dara.Modules.Orchestration.Infrastructure;

public class OrchestrationContext : ModuleContextBase
{
    public DbSet<Participant> Participants { get; set; }
    public DbSet<Group> ParticipantGroups { get; set; }
    public DbSet<AgentRun> AgentRuns { get; set; }
    
    public OrchestrationContext(DbContextOptions options) : base(options)
    {
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(OrchestrationContext).Assembly);
        base.OnModelCreating(modelBuilder);
    }
}