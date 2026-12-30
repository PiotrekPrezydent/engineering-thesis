using Dara.BuildingBlocks.Infrastructure.Configuration;
using Dara.Modules.Groups.Application;
using Dara.Modules.Groups.Application.AgentRuns.InternalCommands.TimeOutPlanGeneration;
using Dara.Modules.Groups.Application.AgentRuns.Queries.Dtos;
using Dara.Modules.Groups.Application.AgentRuns.Queries.GetOverduePlanGenerations;
using Dara.Modules.Groups.Infrastructure.Workers;
using Microsoft.Extensions.Logging;

namespace Dara.Modules.Groups.Infrastructure.AgentRuns.Workers;

// ends the runs that got no plan, for example because their queued command kept failing; without it such a run would take one of
// the places of its author for ever
internal class PlanGenerationTimeoutWorker : TimeoutWorker
{
    public PlanGenerationTimeoutWorker(IModuleCompositionRoot compositionRoot, PlanGenerationTimeoutOptions options, TimeProvider timeProvider,
        ILogger<PlanGenerationTimeoutWorker> logger) : base(compositionRoot, options.PlanTimeout, options.CheckInterval, timeProvider, logger)
    {
    }

    protected override async Task<IReadOnlyList<Guid>> FindOverdueAsync(IGroupsModule module, DateTime startedBefore)
    {
        var runs = await module.ExecuteQueryAsync<GetOverduePlanGenerationsQuery, List<OverduePlanGenerationDto>>(
            new GetOverduePlanGenerationsQuery(startedBefore));
        return runs.Select(r => r.AgentRunId).ToList();
    }

    protected override Task TimeOutAsync(IGroupsModule module, Guid id)
    {
        return module.ExecuteCommandAsync(new TimeOutPlanGenerationCommand(id));
    }
}
