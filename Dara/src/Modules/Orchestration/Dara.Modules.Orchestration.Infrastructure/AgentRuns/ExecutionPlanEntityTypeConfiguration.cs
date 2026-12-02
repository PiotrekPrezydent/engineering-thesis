using Dara.BuildingBlocks.Infrastructure.Common.Extensions;
using Dara.Modules.Orchestration.Domain.AgentRuns.ExecutionPlans;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Dara.Modules.Orchestration.Infrastructure.AgentRuns;

// steps change state often, so each one is a row of its own and not an item of a json list
public class ExecutionPlanEntityTypeConfiguration : IEntityTypeConfiguration<ExecutionPlan>
{
    public void Configure(EntityTypeBuilder<ExecutionPlan> builder)
    {
        builder.ToTable(ExecutionPlan.DbTableName);

        builder.HasKey(x => x.Id);

        builder.Ignore(x => x.NextStep);
        builder.Ignore(x => x.StepInProgress);

        builder.HasMany(x => x.Steps)
            .WithOne()
            .HasForeignKey("ExecutionPlanId")
            .OnDelete(DeleteBehavior.Cascade);

        builder.Navigation(x => x.Steps)
            .HasField("_steps")
            .UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}
