using Dara.BuildingBlocks.Infrastructure.Common.Extensions;
using Dara.Modules.Groups.Domain.AgentRuns.ExecutionPlans;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Dara.Modules.Groups.Infrastructure.AgentRuns;

// steps change state often, so each one is a row of its own and not an item of a json list
internal class ExecutionPlanEntityTypeConfiguration : IEntityTypeConfiguration<ExecutionPlan>
{
    public void Configure(EntityTypeBuilder<ExecutionPlan> builder)
    {
        builder.ToTable(ExecutionPlan.DbTableName);

        // added to a run already read, so the domain gives the id
        builder.HasKey(p => p.Id);
        builder.Property(p => p.Id).ValueGeneratedNever();

        builder.Property(p => p.AnswerTemplate).HasMaxLength(ExecutionPlan.MaxAnswerTemplateLength);

        builder.Ignore(p => p.NextStep);
        builder.Ignore(p => p.StepInProgress);

        builder.HasMany(p => p.Steps)
            .WithOne()
            .HasForeignKey("ExecutionPlanId")
            .IsRequired()
            .OnDelete(DeleteBehavior.Cascade);

        builder.Navigation(p => p.Steps)
            .HasField("_steps")
            .UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}
