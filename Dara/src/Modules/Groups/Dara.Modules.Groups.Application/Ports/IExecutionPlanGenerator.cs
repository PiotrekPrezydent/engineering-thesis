using Dara.Modules.Groups.Application.AgentRuns.Planning;

namespace Dara.Modules.Groups.Application.Ports;

// one loop for every provider; a failure is a result, not an exception, because the run keeps its reason and usage
public interface IExecutionPlanGenerator
{
    Task<PlanGenerationResult> GenerateAsync(PlanGenerationRequest request, CancellationToken cancellationToken);
}
