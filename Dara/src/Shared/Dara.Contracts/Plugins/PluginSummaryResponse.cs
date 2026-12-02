namespace Dara.Contracts.Plugins;

public record PluginSummaryResponse(Guid Id, string Name, string? Description, string CurrentVersion, bool AllowsAutoUpdate);
