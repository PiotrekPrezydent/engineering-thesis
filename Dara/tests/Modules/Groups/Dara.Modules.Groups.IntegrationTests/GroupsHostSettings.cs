using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;

namespace Dara.Modules.Groups.IntegrationTests;

// what a test may change in its host. The timeout clock is only the one of the worker that times out tool calls and the plan clock of
// the one that times out plans, the queues of the module keep the real time; real providers replace the scripted model, they reach
// only the private host:port allowed here. A module clock is the one of the whole module, which then runs no loops, so the test sends
// the commands of the loops itself. A database given here outlives the host, so the next one continues with other server keys
public record GroupsHostSettings(
    TimeProvider? TimeoutClock = null,
    int ModelTimeoutSeconds = 5,
    bool RealProviders = false,
    string? AllowedPrivateHost = null,
    TimeProvider? ModuleClock = null,
    TimeProvider? PlanClock = null,
    Action<DbContextOptionsBuilder>? Database = null,
    ServerKeys? Keys = null);

// the key of the server for its secrets and the one it replaced
public record ServerKeys(string Current, int Version, string? Previous = null)
{
    public static string NewKey() => Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
}
