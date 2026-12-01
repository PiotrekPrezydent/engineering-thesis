namespace Dara.Server.Modules.Plugins.Application.Installations.GetAvailablePlugins;

public record AvailablePluginDto(
    Guid PluginId,
    Guid CollectionId,
    string CollectionName,
    string Name,
    string? Description,
    string CurrentVersion,
    bool IsInstalled);
