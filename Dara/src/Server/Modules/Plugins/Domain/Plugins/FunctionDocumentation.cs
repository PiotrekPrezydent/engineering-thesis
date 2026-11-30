using Dara.Server.BuildingBlocks.Domain;

namespace Dara.Server.Modules.Plugins.Domain.Plugins;

// what a person wrote about one function, by its name, for every release; a parameter has an entry once described or
// bound
public class FunctionDocumentation : Entity
{
    public string FunctionName { get; private set; }

    public string Description { get; private set; }

    public IReadOnlyList<ParameterDocumentation> Parameters => _parameters.AsReadOnly();
    private List<ParameterDocumentation> _parameters;

    // ef core fills the properties
#pragma warning disable CS8618
    private FunctionDocumentation() { }
#pragma warning restore CS8618

    private FunctionDocumentation(string functionName)
    {
        FunctionName = functionName;
        Description = "";
        _parameters = [];
    }

    internal static FunctionDocumentation Create(string functionName)
    {
        return new FunctionDocumentation(functionName);
    }

    public ParameterDocumentation? FindParameter(string parameterName)
    {
        return _parameters.FirstOrDefault(p => p.ParameterName == parameterName);
    }

    internal void Describe(string description)
    {
        Description = description.Trim();
    }

    internal void DescribeParameter(string parameterName, string description)
    {
        Change(parameterName, p => p with { Description = description.Trim() });
    }

    internal void Bind(string parameterName, ParameterBinding binding)
    {
        Change(parameterName, p => p with { Binding = binding });
    }

    internal void Unbind(string parameterName)
    {
        Change(parameterName, p => p with { Binding = null });
    }

    // texts of [Description] fill only empty fields, so what a person wrote always wins
    internal void Prefill(FunctionHint hint)
    {
        if (Description.Length == 0 && !string.IsNullOrWhiteSpace(hint.Description))
        {
            Describe(hint.Description);
        }

        foreach (var parameter in hint.Parameters.Where(p => !string.IsNullOrWhiteSpace(p.Description)))
        {
            if (FindParameter(parameter.ParameterName) is not { Description.Length: > 0 })
            {
                DescribeParameter(parameter.ParameterName, parameter.Description);
            }
        }
    }

    // the list is replaced, not changed in place, so the json column sees the change
    private void Change(string parameterName, Func<ParameterDocumentation, ParameterDocumentation> change)
    {
        var current = FindParameter(parameterName) ?? new ParameterDocumentation(parameterName, "", null);
        _parameters = _parameters.Where(p => p.ParameterName != parameterName).Append(change(current)).ToList();
    }
}
