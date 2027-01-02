using System.Net;
using Dara.Contracts.Errors;

namespace Dara.Clients.Sdk.Api.Http;

// the server answers 409 member_not_ready, client_not_ready and concurrency_conflict and 429 without saving anything, so
// these are tried again after a short pause, also for POST; a 429 waits as long as its Retry-After says, and one that asks
// for a longer pause than a caller would wait goes to the caller. Every other refusal, a timeout and a 5xx go to the
// caller at once
internal static class RetryPolicy
{
    private static readonly TimeSpan LongestRetryAfter = TimeSpan.FromSeconds(10);

    private static readonly TimeSpan[] Delays =
    [
        TimeSpan.FromSeconds(0.5),
        TimeSpan.FromSeconds(1),
        TimeSpan.FromSeconds(2)
    ];

    // the pause before the next try, null when the refusal goes to the caller; the pauses are spread by a quarter either
    // way, so clients refused together do not come back together, but never below the Retry-After
    public static TimeSpan? NextDelay(DaraApiException problem, int retriesSoFar)
    {
        if (!IsRefusedForNow(problem) || retriesSoFar >= Delays.Length || problem.RetryAfter > LongestRetryAfter)
            return null;

        var delay = Delays[retriesSoFar] * (0.75 + Random.Shared.NextDouble() * 0.5);
        return problem.RetryAfter is { } retryAfter ? retryAfter + delay : delay;
    }

    // the same request can pass later: the server failed, did not wait for the request or refused it only for now. The
    // answer to a tool call and a refresh of the session keep trying these, everything else is final
    public static bool IsTransient(DaraApiException problem)
    {
        return (int)problem.StatusCode >= 500 || problem.StatusCode == HttpStatusCode.RequestTimeout || IsRefusedForNow(problem);
    }

    private static bool IsRefusedForNow(DaraApiException problem)
    {
        return problem.StatusCode == HttpStatusCode.TooManyRequests
            || problem.StatusCode == HttpStatusCode.Conflict
            && (problem.Is(GroupsErrorCodes.MemberNotReady) || problem.Is(PluginsErrorCodes.ClientNotReady)
                || problem.Is(CommonErrorCodes.ConcurrencyConflict));
    }
}
