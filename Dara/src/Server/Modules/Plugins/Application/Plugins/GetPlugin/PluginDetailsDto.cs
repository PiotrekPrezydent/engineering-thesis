namespace Dara.Server.Modules.Plugins.Application.Plugins.GetPlugin;

public record PluginDetailsDto(
    Guid Id,
    Guid CollectionId,
    string Name,
    string? Description,
    bool IsRemoved,
    bool AllowsAutoUpdate,
    Guid CurrentReleaseId,
    IReadOnlyList<ReleaseDto> Releases,
    IReadOnlyList<FunctionDto> Functions,
    IReadOnlyList<VariableDto> Variables);
