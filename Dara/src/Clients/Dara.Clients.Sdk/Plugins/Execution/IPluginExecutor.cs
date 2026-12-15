using Dara.Contracts.Plugins.Responses;

namespace Dara.Clients.Sdk.Plugins.Execution;

// runs the methods of one installation, in the process of the app or in a process of its own. LoadAsync with another
// release loads it instead of the old one; with the same release (by hash) it only takes the new values of the settings,
// so a change of the settings needs no restart
internal interface IPluginExecutor : IAsyncDisposable
{
    // the problems of the methods by method key (empty when all of them run); a release that cannot be loaded at all
    // (a broken file, a process that does not start) throws and the release loaded before stays
    Task<IReadOnlyDictionary<string, string>> LoadAsync(PluginRelease release, CancellationToken cancellationToken);

    // a method that is not loaded is a failed call
    Task<FunctionOutcome> InvokeAsync(FunctionInvocation invocation, CancellationToken cancellationToken);

    // nothing stays loaded; in the process of the app calls that run go on to their end, a process of its own cancels them
    // and gets 5 s before it is killed
    Task UnloadAsync();
}

// a release of an installation as the executor gets it: the file checked against the hash and the methods of the
// manifest with the values of the settings (none for a target that waits for its confirmation)
internal sealed record PluginRelease(
    Guid InstallationId,
    string PluginName,
    string Hash,
    string AssemblyPath,
    IReadOnlyList<ManifestMethodResponse> Methods);
