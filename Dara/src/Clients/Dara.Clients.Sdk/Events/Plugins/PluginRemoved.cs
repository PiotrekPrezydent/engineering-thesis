namespace Dara.Clients.Sdk.Events.Plugins;

// the installation is gone from the manifest, its methods do not run any more
public sealed record PluginRemoved(Guid InstallationId, string PluginName) : DaraClientEvent;
