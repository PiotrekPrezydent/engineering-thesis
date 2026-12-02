using Dara.BuildingBlocks.Infrastructure.Common.Extensions;
using Dara.Modules.Orchestration.Domain.AgentRuns.ExecutionPlans;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Dara.Modules.Orchestration.Infrastructure.AgentRuns;

public class PlanStepEntityTypeConfiguration : IEntityTypeConfiguration<PlanStep>
{
    public void Configure(EntityTypeBuilder<PlanStep> builder)
    {
        builder.ToTable(PlanStep.DbTableName);

        builder.HasKey(x => x.Id);

        builder.Property(x => x.Status).HasConversion<string>();

        builder.Ignore(x => x.IsInProgress);
        builder.Ignore(x => x.IsEnded);

        // the source of an argument is a closed hierarchy, written with its discriminator
        builder.Property(x => x.Call).HasJsonConversion();
        builder.Property(x => x.SentArguments).HasJsonConversion();
    }
}
