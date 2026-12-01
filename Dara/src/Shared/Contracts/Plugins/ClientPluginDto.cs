namespace Dara.Shared.Contracts.Plugins;

// release id and hash are of the target release, the file the client must have
public record ClientPluginDto(
    Guid PluginInstallationId,
    string PluginName,
    Guid ReleaseId,
    string ReleaseHash,
    bool IsEnabled,
    IReadOnlyList<ClientFunctionDto> Functions,
    IReadOnlyList<ClientVariableDto> Variables);
