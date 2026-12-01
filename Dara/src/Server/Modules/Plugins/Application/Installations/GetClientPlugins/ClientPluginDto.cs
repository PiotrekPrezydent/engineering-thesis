namespace Dara.Server.Modules.Plugins.Application.Installations.GetClientPlugins;

// release id and hash are of the target release, the file the client must have; the installed release is the one this
// client confirmed last (null before the first confirmation), so a client that restarts loads it while the target is
// not confirmed yet and confirms nothing when both are the same
public record ClientPluginDto(
    Guid PluginInstallationId,
    string PluginName,
    Guid ReleaseId,
    string ReleaseHash,
    Guid? InstalledReleaseId,
    string? InstalledReleaseHash,
    bool IsEnabled,
    IReadOnlyList<ClientFunctionDto> Functions,
    IReadOnlyList<ClientVariableDto> Variables);
