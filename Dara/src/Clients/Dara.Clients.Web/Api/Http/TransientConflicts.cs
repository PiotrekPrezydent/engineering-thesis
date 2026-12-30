using Dara.Contracts.Errors;

namespace Dara.Clients.Web.Api.Http;

// 409 answers that clear by themselves: a client registered a moment ago that a module does not know yet
// (member_not_ready, client_not_ready) and a parallel change of the same resource (concurrency_conflict); the server saved nothing, so the transport sends
// the same request again after a short pause, and after the last pause the problem goes to the page
public static class TransientConflicts
{
    private static readonly TimeSpan[] Delays =
    [
        TimeSpan.FromMilliseconds(300),
        TimeSpan.FromMilliseconds(800),
        TimeSpan.FromMilliseconds(1500)
    ];

    public static bool Is(ApiProblem problem)
        => problem.Status == 409 && (problem.Is(GroupsErrorCodes.MemberNotReady) || problem.Is(PluginsErrorCodes.ClientNotReady)
            || problem.Is(CommonErrorCodes.ConcurrencyConflict));

    // the pause before the next try, null when the problem goes to the page; the server sends no Retry-After, and the
    // pauses are spread by a quarter either way so that requests refused together do not come back together
    public static TimeSpan? NextDelay(ApiProblem problem, int retriesSoFar)
    {
        if (!Is(problem) || retriesSoFar >= Delays.Length)
            return null;

        return Delays[retriesSoFar] * (0.75 + Random.Shared.NextDouble() * 0.5);
    }
}
