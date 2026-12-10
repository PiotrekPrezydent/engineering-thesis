namespace Dara.Modules.Orchestration.Domain.Groups.Rules;

public class PromptMustBeProvidedRule : IBusinessRule
{
    private readonly string? _prompt;

    public PromptMustBeProvidedRule(string? prompt)
    {
        _prompt = prompt;
    }

    public string Message => "Prompt must be provided";
    public bool IsBroken()
    {
        return string.IsNullOrWhiteSpace(_prompt);
    }
}
