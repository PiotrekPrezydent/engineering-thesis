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
