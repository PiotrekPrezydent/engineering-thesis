using Dara.BuildingBlocks.Infrastructure.Common.Extensions;
using Dara.Modules.Groups.Domain.AgentRuns.ExecutionPlans;
using Dara.Modules.Groups.Infrastructure.Persistence.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Dara.Modules.Groups.Infrastructure.AgentRuns;

internal class PlanStepEntityTypeConfiguration : IEntityTypeConfiguration<PlanStep>
{
    public void Configure(EntityTypeBuilder<PlanStep> builder)
    {
        builder.ToTable(PlanStep.DbTableName);

        // the step is known by the id of its tool call; no foreign key, the call exists only once the step is requested
        builder.HasKey(s => s.ToolCallId);
        builder.Property(s => s.ToolCallId).ValueGeneratedNever();

        // the index takes the place of the one of the foreign key alone; the plan makes the shadow property
        builder.Property(s => s.Number);
        builder.Property<ExecutionPlanId>("ExecutionPlanId");
        builder.HasIndex("ExecutionPlanId", nameof(PlanStep.Number)).IsUnique();
        builder.Property(s => s.Status).HasConversion<string>();
        builder.Ignore(s => s.IsInProgress);

        // the source of an argument is a closed hierarchy, written with its discriminator
        builder.Property(s => s.Call)
            .HasJsonConversion(ArgumentSourcePolymorphism.JsonOptions)
            .IsRequired();
    }
}
