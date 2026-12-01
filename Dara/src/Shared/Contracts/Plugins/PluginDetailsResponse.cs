namespace Dara.Shared.Contracts.Plugins;

public record PluginDetailsResponse(
    Guid Id,
    Guid CollectionId,
    string Name,
    string? Description,
    bool IsRemoved,
    bool AllowsAutoUpdate,
    Guid CurrentReleaseId,
    IReadOnlyList<ReleaseResponse> Releases,
    IReadOnlyList<FunctionResponse> Functions,
    IReadOnlyList<VariableResponse> Variables);
