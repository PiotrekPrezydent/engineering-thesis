using Dara.Modules.Groups.Domain.AgentRuns;
using Microsoft.Extensions.AI;

namespace Dara.Modules.Groups.Infrastructure.AgentRuns.Planning;

// what the responses of the model cost so far and how many of its calls went back to it with an error; it outlives an exception
// or a time limit of a later response
internal sealed class UsageMeter
{
    public TokenUsage Total { get; private set; } = TokenUsage.None;
    public int Responses { get; private set; }
    public int RejectedCalls { get; private set; }

    public void Add(ChatResponse response)
    {
        Responses++;
        Total = Total.Add(new TokenUsage(response.Usage?.InputTokenCount ?? 0, response.Usage?.OutputTokenCount ?? 0));
    }

    public void AddRejected(int calls)
    {
        RejectedCalls += calls;
    }
}
