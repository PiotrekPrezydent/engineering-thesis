namespace Dara.Clients.Sdk.Events.Plugins;

// the console process of an installation ended unexpectedly (a closed window, a crash of the plugin); its waiting calls
// failed, WillRestart says whether the next call starts it again
public sealed record PluginProcessExited(Guid InstallationId, string PluginName, int ExitCode, bool WillRestart) : DaraClientEvent;
