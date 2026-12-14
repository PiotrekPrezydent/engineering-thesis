using System.Reflection;

namespace Dara.Clients.Sdk.Plugins;

// a method this client runs now: the method of the confirmed release and the values of the settings of its installation
// (parameter name to json): a fixed value always replaces the argument of the model, a default one fills a missing one
internal sealed record LoadedFunction(
    Guid InstallationId,
    string PluginName,
    string MethodKey,
    Type Type,
    MethodInfo Method,
    IReadOnlyDictionary<string, string> DefaultValues,
    IReadOnlyDictionary<string, string> FixedValues);

public enum InstallationLoadState
{
    // the confirmed release is loaded and its methods run
    Loaded,
    // no release is confirmed yet, or the target waits for its confirmation
    Installing,
    // the target or the confirmed release could not be downloaded, checked or loaded
    Failed
}

// an installation as the client sees it, for a console or a UI; functions are the method keys (Class.Method) of the
// confirmed release that the manifest lets it run
public sealed record InstallationView(
    Guid InstallationId,
    string PluginName,
    Guid TargetReleaseId,
    Guid? InstalledReleaseId,
    InstallationLoadState State,
    string? Error,
    IReadOnlyList<string> Functions);
