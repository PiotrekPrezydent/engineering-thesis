using Dara.Shared.Contracts.Types;

namespace Dara.Shared.Contracts.Plugins;

public record FunctionResponse(string Name, string Description, IReadOnlyList<ParameterResponse> Parameters, TypeDescription? Returns);
