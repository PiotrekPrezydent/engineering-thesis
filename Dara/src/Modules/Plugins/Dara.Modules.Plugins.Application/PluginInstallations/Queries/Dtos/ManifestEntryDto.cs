namespace Dara.Modules.Plugins.Application.PluginInstallations.Queries.Dtos;

// release id and hash are of the target release, the file the client must have; the installed release is the one this
// client confirmed last (null before the first confirmation), so a client that restarts loads it while the target is
// not confirmed yet and confirms nothing when both are the same, unless it reported a failure before (HasFailed)
public record ManifestEntryDto(
    Guid PluginInstallationId,
    string PluginName,
    Guid ReleaseId,
    string ReleaseHash,
    Guid? InstalledReleaseId,
    string? InstalledReleaseHash,
    bool HasFailed,
    IReadOnlyList<ManifestMethodDto> Methods);
