using System.Collections.Concurrent;
using Dara.Modules.Groups.Domain.AgentRuns;

namespace Dara.Modules.Groups.Application.AgentRuns.Planning;

// the runs a model works on now, so the end of a run can interrupt its request. One server makes the plans, so its memory is enough;
// after a restart there is nothing to interrupt
public sealed class RunningPlanGenerations
{
    private readonly ConcurrentDictionary<AgentRunId, CancellationTokenSource> _running = new();

    // dispose ends it; call it before the run is read, then an end of the run is either seen in the run or interrupts the request
    public Generation Start(AgentRunId agentRunId, CancellationToken cancellationToken)
    {
        var source = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        _running[agentRunId] = source;
        return new Generation(this, agentRunId, source);
    }

    public async Task InterruptAsync(AgentRunId agentRunId)
    {
        if (!_running.TryGetValue(agentRunId, out var source))
            return;

        try
        {
            await source.CancelAsync();
        }
        catch (ObjectDisposedException)
        {
            // the generation ended in this moment
        }
    }

    public sealed class Generation(RunningPlanGenerations generations, AgentRunId agentRunId, CancellationTokenSource source) : IDisposable
    {
        public CancellationToken Token { get; } = source.Token;

        public void Dispose()
        {
            generations._running.TryRemove(KeyValuePair.Create(agentRunId, source));
            source.Dispose();
        }
    }
}
