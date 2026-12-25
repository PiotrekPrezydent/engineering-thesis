using Dara.Modules.Groups.Domain.AgentRuns;
using Microsoft.Extensions.AI;

namespace Dara.Modules.Groups.Infrastructure.AgentRuns.Planning;

// what the responses of the model cost so far; it outlives an exception or a time limit of a later one
internal sealed class UsageMeter
{
    public TokenUsage Total { get; private set; } = TokenUsage.None;

    public void Add(ChatResponse response)
    {
        Total = Total.Add(new TokenUsage(response.Usage?.InputTokenCount ?? 0, response.Usage?.OutputTokenCount ?? 0));
    }
}
