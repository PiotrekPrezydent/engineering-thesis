using Dara.Contracts.Types;

namespace Dara.Contracts.Plugins.Responses;

// Key is Class.Method, the MethodKey of the documentation, the settings and the manifest
public record MethodResponse(
    string Key,
    string TypeFullName,
    string Name,
    string? Description,
    IReadOnlyList<ParameterResponse> Parameters,
    TypeDescription? Returns);
