namespace Dara.Contracts.Plugins.Responses;

// the methods of the current release with its newest documentation
public record PluginDetailsResponse(
    Guid Id,
    Guid ServerId,
    Guid OwnerId,
    string Name,
    string? Description,
    bool IsRemoved,
    Guid CurrentReleaseId,
    IReadOnlyList<ReleaseResponse> Releases,
    IReadOnlyList<MethodResponse> Methods);
