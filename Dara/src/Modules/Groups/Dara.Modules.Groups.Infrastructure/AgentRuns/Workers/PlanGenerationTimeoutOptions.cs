namespace Dara.Modules.Groups.Infrastructure.AgentRuns.Workers;

// from Modules:Groups:PlanGenerator; the limit counts from the start of the run and has to cover the wait for a free model call and
// a few retries, the limit of one generation is TimeoutSeconds
public record PlanGenerationTimeoutOptions
{
    public TimeSpan PlanTimeout { get; init; } = TimeSpan.FromMinutes(10);

    public TimeSpan CheckInterval { get; init; } = TimeSpan.FromSeconds(15);
}
