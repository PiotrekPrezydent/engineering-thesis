using Dara.Contracts.Types;

namespace Dara.Contracts.Plugins.Responses;

// the type and the default come from the code, the rest from the documentation
public record ParameterResponse(
    string Name,
    TypeDescription Type,
    bool IsRequired,
    string? DefaultJson,
    string? Description,
    bool IsConfigurable,
    bool IsHidden);
