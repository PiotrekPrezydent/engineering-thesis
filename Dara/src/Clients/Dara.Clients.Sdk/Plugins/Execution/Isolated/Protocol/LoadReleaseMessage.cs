using Dara.Contracts.Plugins.Responses;

namespace Dara.Clients.Sdk.Plugins.Execution.Isolated.Protocol;

// app to process: the release to load (its file checked against the hash) and the methods of the manifest with the values
// of the settings; the same hash again only takes the new values
internal sealed record LoadReleaseMessage(
    Guid InstallationId,
    string PluginName,
    string Hash,
    string AssemblyPath,
    IReadOnlyList<ManifestMethodResponse> Methods) : PipeMessage;
