namespace Dara.Modules.Groups.IntegrationTests;

// what a test may change in its host. The timeout clock is only the one of the worker that
// times out tool calls and the plan clock of the one that times out plans, the queues of the module keep the real
// time; real providers replace the scripted model, they reach only the private host:port allowed here. A module clock is the one of
// the whole module, which then runs no loops: the order of queued commands is shared by the process and needs a clock that runs, so
// the test sends the commands of the loops itself
public record GroupsHostSettings(
    TimeProvider? TimeoutClock = null,
    int ModelTimeoutSeconds = 5,
    bool RealProviders = false,
    string? AllowedPrivateHost = null,
    TimeProvider? ModuleClock = null,
    TimeProvider? PlanClock = null);
