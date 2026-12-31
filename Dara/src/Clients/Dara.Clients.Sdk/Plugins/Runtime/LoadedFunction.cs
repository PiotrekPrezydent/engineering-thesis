using Dara.Clients.Sdk.Plugins.Execution;

namespace Dara.Clients.Sdk.Plugins.Runtime;

// a method this client runs now, found by the installation and its key, and the executor that has it loaded with the
// settings of the installation; no Type or MethodInfo, because in the mode IsolatedConsole the method lives in another
// process
internal sealed record LoadedFunction(string MethodKey, IPluginExecutor Executor);
