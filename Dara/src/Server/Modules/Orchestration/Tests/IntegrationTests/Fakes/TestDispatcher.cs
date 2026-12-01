using Dara.Server.Modules.Orchestration.Application.AgentRuns.ExecutePlan;

namespace Dara.Server.Modules.Orchestration.IntegrationTests.Fakes;

// a client that takes every step unless a test answers otherwise; it keeps every step it got
public class TestDispatcher : IPlanStepDispatcher
{
    private readonly List<PlanStepDelivery> _deliveries = new();
    private readonly Lock _lock = new();

    public Func<PlanStepDelivery, Task<PlanStepDeliveryResult>> Respond { get; set; } =
        _ => Task.FromResult<PlanStepDeliveryResult>(new PlanStepAccepted());

    public IReadOnlyList<PlanStepDelivery> Deliveries
    {
        get
        {
            lock (_lock)
                return _deliveries.ToList();
        }
    }

    public async Task<PlanStepDeliveryResult> DispatchAsync(PlanStepDelivery delivery, CancellationToken cancellationToken)
    {
        lock (_lock)
            _deliveries.Add(delivery);

        return await Respond(delivery);
    }

    public async Task<PlanStepDelivery> WaitForDeliveryAsync(int number)
    {
        await OrchestrationModuleHost.WaitUntilAsync(() => Task.FromResult(Deliveries.Count >= number), $"delivery of step {number}");
        return Deliveries[number - 1];
    }
}
