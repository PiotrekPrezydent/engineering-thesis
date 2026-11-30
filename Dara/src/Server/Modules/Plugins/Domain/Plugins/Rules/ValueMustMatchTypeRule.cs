using Dara.Server.BuildingBlocks.Domain;
using Dara.Server.Modules.Plugins.Domain.Types;

namespace Dara.Server.Modules.Plugins.Domain.Plugins.Rules;

// a json value of a variable, the message lists what is wrong
public class ValueMustMatchTypeRule : IBuisnessRule
{
    private readonly IReadOnlyList<string> _problems;

    public ValueMustMatchTypeRule(TypeDescription type, string? json)
    {
        _problems = json is null ? ["is required"] : type.Validate(json);
    }

    public string Message => $"Value does not match its type: {string.Join("; ", _problems)}";

    public bool IsBroken()
    {
        return _problems.Count > 0;
    }
}
