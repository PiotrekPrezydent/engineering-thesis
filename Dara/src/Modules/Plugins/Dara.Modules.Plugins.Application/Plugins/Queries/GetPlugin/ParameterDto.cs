using Dara.Modules.Plugins.Domain.Types;

namespace Dara.Modules.Plugins.Application.Plugins.Queries.GetPlugin;

public record ParameterDto(
    string Name,
    TypeDescriptor Type,
    bool IsRequired,
    string? DefaultJson,
    string? Description,
    bool IsConfigurable,
    bool IsHidden);
