namespace Dara.Modules.Groups.Infrastructure.AgentRuns.Planning;

// limits of one plan generation from Modules:Groups:PlanGenerator, the loop of microsoft.extensions.ai would allow 40 rounds
public record ExecutionPlanGeneratorOptions(int TimeoutSeconds = 60, int MaximumIterations = 16);
