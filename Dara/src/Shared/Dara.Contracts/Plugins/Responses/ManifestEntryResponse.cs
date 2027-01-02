namespace Dara.Contracts.Plugins.Responses;

// ReleaseId and ReleaseHash are of the target release, the file the client must have; the installed release is the one
// it confirmed last, so after a restart it loads that one until the target is confirmed. HasFailed is the last report of the
// client: once the release loads, the client confirms it again
public record ManifestEntryResponse(
    Guid PluginInstallationId,
    string PluginName,
    Guid ReleaseId,
    string ReleaseHash,
    Guid? InstalledReleaseId,
    string? InstalledReleaseHash,
    bool HasFailed,
    IReadOnlyList<ManifestMethodResponse> Methods);
