using Dara.Contracts.Types;

namespace Dara.Contracts.Plugins;

public record FunctionResponse(string Name, string Description, IReadOnlyList<ParameterResponse> Parameters, TypeDescription? Returns);
