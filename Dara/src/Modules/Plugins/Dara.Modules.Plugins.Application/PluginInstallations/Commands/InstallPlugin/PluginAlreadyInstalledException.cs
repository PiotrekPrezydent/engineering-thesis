namespace Dara.Modules.Plugins.Application.PluginInstallations.Commands.InstallPlugin;

// a client has a plugin once, the api turns it into 409; of two parallel installs the unique index stops the second
public class PluginAlreadyInstalledException : Exception
{
    public PluginAlreadyInstalledException(Guid clientId, Guid pluginId) : base($"Client {clientId} already has plugin {pluginId}")
    {
        ClientId = clientId;
        PluginId = pluginId;
    }

    public Guid ClientId { get; }

    public Guid PluginId { get; }
}
