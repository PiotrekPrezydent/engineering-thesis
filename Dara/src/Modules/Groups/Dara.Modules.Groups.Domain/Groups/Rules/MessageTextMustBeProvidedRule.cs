namespace Dara.Modules.Groups.Domain.Groups.Rules;

public class MessageTextMustBeProvidedRule : IBusinessRule
{
    private readonly string? _text;

    public MessageTextMustBeProvidedRule(string? text)
    {
        _text = text;
    }

    public string Message => "A message must have a text";

    public bool IsBroken()
    {
        return string.IsNullOrWhiteSpace(_text);
    }
}
