namespace Dara.Clients.Sdk.Events.Plugins;

// a release of an installation could not be downloaded, checked, loaded or started; the target is reported to the server
public sealed record PluginFailed(Guid InstallationId, string PluginName, Guid ReleaseId, string Reason) : DaraClientEvent;
