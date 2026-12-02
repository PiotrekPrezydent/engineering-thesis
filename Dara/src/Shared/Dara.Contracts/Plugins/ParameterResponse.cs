using Dara.Contracts.Types;

namespace Dara.Contracts.Plugins;

public record ParameterResponse(string Name, TypeDescription Type, bool IsRequired, string? DefaultJson, string Description, ParameterBindingResponse? Binding);
