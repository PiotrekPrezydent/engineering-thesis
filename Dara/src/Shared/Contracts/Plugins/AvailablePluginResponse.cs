namespace Dara.Shared.Contracts.Plugins;

public record AvailablePluginResponse(
    Guid PluginId,
    Guid CollectionId,
    string CollectionName,
    string Name,
    string? Description,
    string CurrentVersion,
    bool IsInstalled);
