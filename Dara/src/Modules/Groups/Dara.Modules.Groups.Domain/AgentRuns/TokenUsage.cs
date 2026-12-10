namespace Dara.Modules.Groups.Domain.AgentRuns;

// tokens of every question the run asked the model, the owner of the key pays for them
public record TokenUsage(long InputTokens, long OutputTokens) : IValueObject
{
    public static TokenUsage None => new(0, 0);

    public TokenUsage Add(TokenUsage other)
    {
        return new TokenUsage(InputTokens + other.InputTokens, OutputTokens + other.OutputTokens);
    }
}
