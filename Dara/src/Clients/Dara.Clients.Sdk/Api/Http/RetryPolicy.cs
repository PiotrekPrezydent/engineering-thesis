using System.Net;
using Dara.Contracts.Errors;

namespace Dara.Clients.Sdk.Api.Http;

// the server answers 409 member_not_ready and concurrency_conflict without saving anything, so these two are tried again
// after a short pause, also for POST; every other refusal, a timeout and a 5xx go to the caller at once
internal static class RetryPolicy
{
    private static readonly TimeSpan[] Delays =
    [
        TimeSpan.FromSeconds(0.5),
        TimeSpan.FromSeconds(1),
        TimeSpan.FromSeconds(2)
    ];

    // the pause before the next try, null when the refusal goes to the caller; the pauses are spread by a quarter either
    // way, so clients refused together do not come back together
    public static TimeSpan? NextDelay(DaraApiException problem, int retriesSoFar)
    {
        if (problem.StatusCode != HttpStatusCode.Conflict
            || !(problem.Is(GroupsErrorCodes.MemberNotReady) || problem.Is(CommonErrorCodes.ConcurrencyConflict))
            || retriesSoFar >= Delays.Length)
            return null;

        return Delays[retriesSoFar] * (0.75 + Random.Shared.NextDouble() * 0.5);
    }
}
