namespace Dara.Modules.Plugins.Domain.Plugins.Documentation;

// the description is for the model
public record MethodDocumentation(
    string MethodKey,
    string Description,
    IReadOnlyList<ParameterDocumentation> Parameters) : IValueObject
{
    public ParameterDocumentation? FindParameter(string name)
    {
        return Parameters.FirstOrDefault(p => p.ParameterName == name);
    }
}
