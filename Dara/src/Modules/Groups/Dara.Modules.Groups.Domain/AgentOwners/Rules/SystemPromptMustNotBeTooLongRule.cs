namespace Dara.Modules.Groups.Domain.AgentOwners.Rules;

// it goes to the model with every prompt of the group; one saved before the limit works until it is saved again
public class SystemPromptMustNotBeTooLongRule : IBusinessRule
{
    public const int MaxLength = 4000;

    private readonly string? _systemPrompt;

    public SystemPromptMustNotBeTooLongRule(string? systemPrompt)
    {
        _systemPrompt = systemPrompt;
    }

    public string Message => $"System prompt can have at most {MaxLength} characters";

    public bool IsBroken()
    {
        return _systemPrompt?.Trim().Length > MaxLength;
    }
}
