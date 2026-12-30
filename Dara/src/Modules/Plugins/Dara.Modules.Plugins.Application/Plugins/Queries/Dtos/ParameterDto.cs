using Dara.Modules.Plugins.Integration.Types;

namespace Dara.Modules.Plugins.Application.Plugins.Queries.Dtos;

public record ParameterDto(
    string Name,
    TypeDto Type,
    bool IsRequired,
    string? DefaultJson,
    string? Description,
    bool IsConfigurable,
    bool IsHidden);
