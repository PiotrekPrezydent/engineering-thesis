using Dara.Modules.Plugins.Domain.Types;

namespace Dara.Modules.Plugins.Domain.Plugins.Signatures;

// one public method read from the .dll, the return type is null for a method without a result; the client needs the full
// type name to create the object
public record MethodSignature(
    string TypeFullName,
    string Name,
    IReadOnlyList<ParameterSignature> Parameters,
    TypeDescriptor? ReturnType) : IValueObject
{
    // Class.Method, the key of documentation, settings and tools, unique in the file
    public string Key => $"{TypeFullName[(TypeFullName.LastIndexOf('.') + 1)..]}.{Name}";

    public ParameterSignature? FindParameter(string name)
    {
        return Parameters.FirstOrDefault(p => p.Name == name);
    }
}
