using Dara.Clients.Sdk.Plugins.Execution;

namespace Dara.Clients.Sdk.Plugins.Runtime;

// a method this client runs now, found by (InstallationId, MethodKey): the method of the confirmed release, the values of
// the settings of its installation (parameter name to json; a fixed value always replaces the argument of the model, a
// default one fills a missing one) and the executor of the installation. No Type or MethodInfo: in the mode
// IsolatedConsole the method lives in another process
internal sealed record LoadedFunction(
    Guid InstallationId,
    string MethodKey,
    string PluginName,
    string TypeFullName,
    string MethodName,
    IReadOnlyDictionary<string, string> DefaultValues,
    IReadOnlyDictionary<string, string> FixedValues,
    IPluginExecutor Executor);
