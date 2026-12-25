namespace Dara.Modules.Groups.IntegrationTests;

// what a test may change in its host. The clock is only the one of the timeout worker, the queues of the module keep the real
// time; real providers replace the scripted model, they reach only the private host:port allowed here
public record GroupsHostSettings(
    TimeProvider? TimeoutClock = null,
    int ModelTimeoutSeconds = 5,
    bool RealProviders = false,
    string? AllowedPrivateHost = null);
