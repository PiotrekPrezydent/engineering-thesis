namespace Dara.Modules.Plugins.Application.Plugins.Queries.GetPlugin;

// the methods of the current release
public record PluginDetailsDto(
    Guid Id,
    Guid ServerId,
    Guid OwnerId,
    string Name,
    string? Description,
    bool IsRemoved,
    Guid CurrentReleaseId,
    IReadOnlyList<ReleaseDto> Releases,
    IReadOnlyList<MethodDto> Methods);
