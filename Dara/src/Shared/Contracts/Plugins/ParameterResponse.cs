using Dara.Shared.Contracts.Functions;

namespace Dara.Shared.Contracts.Plugins;

public record ParameterResponse(string Name, TypeDescription Type, bool IsRequired, string? DefaultJson, string Description, ParameterBindingResponse? Binding);
