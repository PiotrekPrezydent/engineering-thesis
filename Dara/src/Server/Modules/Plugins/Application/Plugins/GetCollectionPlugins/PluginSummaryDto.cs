namespace Dara.Server.Modules.Plugins.Application.Plugins.GetCollectionPlugins;

public record PluginSummaryDto(Guid Id, string Name, string? Description, string CurrentVersion, bool AllowsAutoUpdate);
