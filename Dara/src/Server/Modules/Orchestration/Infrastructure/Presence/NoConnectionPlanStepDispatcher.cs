using Dara.Server.Modules.Orchestration.Application.AgentRuns.ExecutePlan;

namespace Dara.Server.Modules.Orchestration.Infrastructure.Presence;

// a host without a hub cannot reach any client
public sealed class NoConnectionPlanStepDispatcher : IPlanStepDispatcher
{
    public Task<PlanStepDeliveryResult> DispatchAsync(PlanStepDelivery delivery, CancellationToken cancellationToken)
    {
        return Task.FromResult<PlanStepDeliveryResult>(new PlanStepNotDelivered("this host has no connection to clients"));
    }
}