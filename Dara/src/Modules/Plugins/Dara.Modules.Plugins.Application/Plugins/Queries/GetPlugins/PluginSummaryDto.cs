namespace Dara.Modules.Plugins.Application.Plugins.Queries.GetPlugins;

// IsInstalled only in the list of installable plugins
public record PluginSummaryDto(
    Guid Id,
    Guid ServerId,
    string ServerName,
    Guid OwnerId,
    string Name,
    string? Description,
    Guid CurrentReleaseId,
    DateTime CurrentReleaseUploadedAt,
    bool? IsInstalled);
