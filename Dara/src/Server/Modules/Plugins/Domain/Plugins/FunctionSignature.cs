using Dara.Server.BuildingBlocks.Domain;
using Dara.Server.Modules.Plugins.Domain.Types;

namespace Dara.Server.Modules.Plugins.Domain.Plugins;

// one public method read from the .dll, returns is null for a method without a result
public record FunctionSignature(
    string TypeFullName,
    string MethodName,
    IReadOnlyList<ParameterSignature> Parameters,
    TypeDescription? Returns) : IValueObject
{
    // Class.Method, the key of documentation and installed functions, unique in the file
    public string Name => $"{TypeFullName[(TypeFullName.LastIndexOf('.') + 1)..]}.{MethodName}";

    public ParameterSignature? FindParameter(string name)
    {
        return Parameters.FirstOrDefault(p => p.Name == name);
    }
}
