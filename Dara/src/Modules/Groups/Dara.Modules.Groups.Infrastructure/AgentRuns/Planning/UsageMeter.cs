using Dara.Modules.Groups.Domain.AgentRuns;
using Microsoft.Extensions.AI;

namespace Dara.Modules.Groups.Infrastructure.AgentRuns.Planning;

// what the responses of the model cost so far and how many of its calls went back to it with an error; it outlives an exception
// or a time limit of a later response
internal sealed class UsageMeter
{
    private const long MaxTokensOfAResponse = 100_000_000;

    public TokenUsage Total { get; private set; } = TokenUsage.None;
    public int Responses { get; private set; }
    public int RejectedCalls { get; private set; }

    public void Add(ChatResponse response)
    {
        Responses++;
        Total = Total.Add(new TokenUsage(Sensible(response.Usage?.InputTokenCount), Sensible(response.Usage?.OutputTokenCount)));
    }

    // an own model server can report anything
    private static long Sensible(long? tokens)
    {
        return Math.Clamp(tokens ?? 0, 0, MaxTokensOfAResponse);
    }

    public void AddRejected(int calls)
    {
        RejectedCalls += calls;
    }
}
