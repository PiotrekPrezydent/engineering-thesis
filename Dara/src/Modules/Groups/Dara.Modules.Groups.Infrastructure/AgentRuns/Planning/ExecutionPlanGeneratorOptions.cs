namespace Dara.Modules.Groups.Infrastructure.AgentRuns.Planning;

// limits of one plan generation from Modules:Groups:PlanGenerator; one iteration is one response of the model, a plan usually takes
// two (the calls, then the answer template) and every rejected response one more
public record ExecutionPlanGeneratorOptions(int TimeoutSeconds = 60, int MaximumIterations = 4);
