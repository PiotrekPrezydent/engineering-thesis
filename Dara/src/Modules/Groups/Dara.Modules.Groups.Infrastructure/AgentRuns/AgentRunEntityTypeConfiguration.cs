using Dara.BuildingBlocks.Infrastructure.Common.Extensions;
using Dara.BuildingBlocks.Infrastructure.DataAccess.Entities;
using Dara.Modules.Groups.Domain.AgentRuns;
using Dara.Modules.Groups.Domain.AgentRuns.ExecutionPlans;
using Dara.Modules.Groups.Infrastructure.Persistence.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Dara.Modules.Groups.Infrastructure.AgentRuns;

internal class AgentRunEntityTypeConfiguration : IEntityTypeConfiguration<AgentRun>
{
    public void Configure(EntityTypeBuilder<AgentRun> builder)
    {
        builder.ToTable(AgentRun.DbTableName);

        builder.HasKey(r => r.Id);
        builder.Property(r => r.Id).ValueGeneratedNever();

        builder.Property(r => r.Status).HasConversion<string>();

        builder.Property(r => r.AuthorName).IsRequired();

        // frozen at the start; columns of the run table, because the usage of an account is found by its owner in sql
        builder.OwnsOne(r => r.Configuration, configuration =>
        {
            configuration.Property(c => c.AgentOwnerId).IsRequired();
            configuration.Property(c => c.ConfigurationId).IsRequired();
            configuration.Property(c => c.ApiKeyId);
            configuration.Property(c => c.ProviderName).IsRequired();
            configuration.Property(c => c.ModelName).IsRequired();
            configuration.Property(c => c.Endpoint);
            configuration.Property(c => c.SystemPrompt).IsRequired();
            configuration.HasIndex(c => c.AgentOwnerId);
        });
        builder.Navigation(r => r.Configuration).IsRequired();

        // frozen at the start, members with tools whose types are recursive and polymorphic
        builder.Property(r => r.Group)
            .HasJsonConversion(GroupsJson.Columns)
            .IsRequired();
        builder.Ignore(r => r.ParticipantIds);

        builder.OwnsOne(r => r.TokenUsage, usage =>
        {
            usage.Property(u => u.InputTokens);
            usage.Property(u => u.OutputTokens);
        });
        builder.Navigation(r => r.TokenUsage).IsRequired();

        builder.HasOne(r => r.Plan)
            .WithOne()
            .HasForeignKey<ExecutionPlan>("AgentRunId")
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(r => r.GroupId);
        builder.HasIndex(r => r.MessageId);
        builder.HasIndex(r => new { r.StartedAt, r.Id });
        // the runs whose planning takes too long, looked for every few seconds
        builder.HasIndex(r => new { r.Status, r.StartedAt });

        // concurrency token, the domain does not know it; a cancel saved while the model answers makes the answer fail and retry;
        // the steps have rows of their own, with the revision a cancel and the request of a step conflict too
        builder.Property<byte[]>("RowVersion").IsRowVersion();
        builder.HasRevisionOfChildren();
    }
}
