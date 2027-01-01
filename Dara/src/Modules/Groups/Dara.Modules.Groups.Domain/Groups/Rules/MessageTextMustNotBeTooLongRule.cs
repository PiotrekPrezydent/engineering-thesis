namespace Dara.Modules.Groups.Domain.Groups.Rules;

// a prompt goes to the model whole, on the key of the group owner; what the agent answers has a limit of its own
public class MessageTextMustNotBeTooLongRule : IBusinessRule
{
    public const int MaxLength = 4000;

    private readonly string? _text;

    public MessageTextMustNotBeTooLongRule(string? text)
    {
        _text = text;
    }

    public string Message => $"A message can have at most {MaxLength} characters";

    public bool IsBroken()
    {
        return _text?.Length > MaxLength;
    }
}
