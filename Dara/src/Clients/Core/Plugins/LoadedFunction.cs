using System.Reflection;
using Dara.Shared.Contracts.Plugins;

namespace Dara.Clients.Core.Plugins;

// a function this client runs now: the method of the confirmed release, its bindings and the merged values of the
// variables of its installation (key to json)
internal sealed record LoadedFunction(
    Guid FunctionId,
    Guid InstallationId,
    string PluginName,
    string FunctionName,
    Type Type,
    MethodInfo Method,
    IReadOnlyList<ClientBindingDto> Bindings,
    IReadOnlyDictionary<string, string> Variables);

public enum InstallationLoadState
{
    // the confirmed release is loaded and its functions run
    Loaded,
    // no release is confirmed yet, or the target waits for its confirmation
    Installing,
    // the target or the confirmed release could not be downloaded, checked or loaded
    Failed
}

// an installation as the client sees it, for a console or a UI; functions are Class.Method of the confirmed release
public sealed record InstallationView(
    Guid InstallationId,
    string PluginName,
    Guid TargetReleaseId,
    Guid? InstalledReleaseId,
    bool IsEnabled,
    InstallationLoadState State,
    string? Error,
    IReadOnlyList<string> Functions);
