using Dara.Clients.Sdk.Configuration;

namespace Dara.Clients.Sdk.Plugins.Runtime;

// an installation as the client sees it, for a console or a UI; functions are the method keys (Class.Method) of the
// confirmed release that the manifest lets it run, Execution says where they run
public sealed record InstallationView(
    Guid InstallationId,
    string PluginName,
    Guid TargetReleaseId,
    Guid? InstalledReleaseId,
    InstallationLoadState State,
    string? Error,
    IReadOnlyList<string> Functions,
    PluginExecutionMode Execution);
