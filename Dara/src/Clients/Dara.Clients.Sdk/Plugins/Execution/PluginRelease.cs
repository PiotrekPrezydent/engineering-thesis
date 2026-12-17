using Dara.Contracts.Plugins.Responses;

namespace Dara.Clients.Sdk.Plugins.Execution;

// a release of an installation as the executor gets it: the file checked against the hash and the methods of the
// manifest with the values of the settings (none for a target that waits for its confirmation)
internal sealed record PluginRelease(
    Guid InstallationId,
    string PluginName,
    string Hash,
    string AssemblyPath,
    IReadOnlyList<ManifestMethodResponse> Methods);
