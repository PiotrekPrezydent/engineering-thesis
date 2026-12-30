namespace Dara.Contracts.Plugins.Responses;

// IsInstalled only in the list of installable plugins
public record PluginSummaryResponse(
    Guid Id,
    Guid ServerId,
    string ServerName,
    Guid OwnerId,
    string Name,
    string? Description,
    Guid CurrentReleaseId,
    DateTime CurrentReleaseUploadedAt,
    bool? IsInstalled);
