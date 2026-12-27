using Dara.Modules.Groups.Application.AgentRuns.Planning;

namespace Dara.Modules.Groups.Application.Ports;

// one loop for every provider; a failure and a cancel are results, not exceptions, because the run keeps the reason and the usage
public interface IExecutionPlanGenerator
{
    Task<PlanGenerationResult> GenerateAsync(PlanGenerationRequest request, CancellationToken cancellationToken);
}
