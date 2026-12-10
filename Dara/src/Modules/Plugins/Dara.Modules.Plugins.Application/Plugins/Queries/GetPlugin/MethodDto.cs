using Dara.Modules.Plugins.Domain.Types;

namespace Dara.Modules.Plugins.Application.Plugins.Queries.GetPlugin;

// no description when nobody wrote it
public record MethodDto(
    string MethodKey,
    string TypeFullName,
    string Name,
    string? Description,
    IReadOnlyList<ParameterDto> Parameters,
    TypeDescriptor? Returns);
