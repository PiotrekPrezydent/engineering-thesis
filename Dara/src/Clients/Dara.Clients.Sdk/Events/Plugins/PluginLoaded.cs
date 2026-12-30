using Dara.Clients.Sdk.Configuration;

namespace Dara.Clients.Sdk.Events.Plugins;

// the installed release of an installation is ready: its methods (MethodKey Class.Method) run from now on, in the
// process of the app or in the console process of the installation
public sealed record PluginLoaded(
    Guid InstallationId,
    string PluginName,
    Guid ReleaseId,
    IReadOnlyList<string> Functions,
    PluginExecutionMode Execution) : DaraClientEvent;
