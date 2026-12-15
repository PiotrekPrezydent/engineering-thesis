namespace Dara.Clients.Sdk.Events.Plugins;

// the manifest could not be read; the next signal or connection tries again
public sealed record PluginSyncFailed(string Reason) : DaraClientEvent;
