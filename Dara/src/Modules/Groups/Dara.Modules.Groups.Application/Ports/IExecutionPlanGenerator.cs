using Dara.Modules.Groups.Application.AgentRuns.Planning;

namespace Dara.Modules.Groups.Application.Ports;

// a call of a model over the network with a key and a time limit, so the port is here and infrastructure implements it;
// one loop for every provider, a failure is a result, not an exception
public interface IExecutionPlanGenerator
{
    Task<PlanGenerationResult> GenerateAsync(PlanGenerationRequest request, CancellationToken cancellationToken);
}
