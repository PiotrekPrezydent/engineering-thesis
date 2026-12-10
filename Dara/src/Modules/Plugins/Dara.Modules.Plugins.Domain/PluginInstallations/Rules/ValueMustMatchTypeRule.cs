using Dara.Modules.Plugins.Domain.Types;

namespace Dara.Modules.Plugins.Domain.PluginInstallations.Rules;

// a json value of a parameter, the message lists what is wrong
public class ValueMustMatchTypeRule : IBusinessRule
{
    private readonly IReadOnlyList<string> _problems;

    public ValueMustMatchTypeRule(TypeDescriptor type, string? json)
    {
        _problems = json is null ? ["is required"] : type.Validate(json);
    }

    public string Message => $"Value does not match its type: {string.Join("; ", _problems)}";

    public bool IsBroken()
    {
        return _problems.Count > 0;
    }
}
