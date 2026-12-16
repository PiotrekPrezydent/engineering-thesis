using Dara.DevTools.Runtime.State;

namespace Dara.DevTools.Runtime.Readiness;

// the state of a part for the start and for status; Degraded is ready with a warning (the queues of the modules of
// Dara.Api have postponed or old messages)
public enum HealthState
{
    Stopped,
    Starting,
    Healthy,
    Degraded,
    Unhealthy,
    Unknown
}

public static class HealthStates
{
    public static bool IsReady(this HealthState state)
    {
        return state is HealthState.Healthy or HealthState.Degraded;
    }

    // a job or a build: running, its last exit code, or never run
    public static HealthState OfJob(RunStateEntry? entry, PartProcess? process)
    {
        return process is { IsRunning: true } ? HealthState.Starting
            : entry?.ExitCode is 0 ? HealthState.Healthy
            : entry?.ExitCode is not null ? HealthState.Unhealthy
            : entry is null ? HealthState.Stopped
            : HealthState.Unknown;
    }

    // a process of its own: running, or stopped
    public static HealthState OfProcess(PartProcess? process)
    {
        return process is { IsRunning: true } ? HealthState.Healthy : HealthState.Stopped;
    }
}
