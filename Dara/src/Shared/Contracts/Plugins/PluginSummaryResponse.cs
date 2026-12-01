namespace Dara.Shared.Contracts.Plugins;

public record PluginSummaryResponse(Guid Id, string Name, string? Description, string CurrentVersion, bool AllowsAutoUpdate);
