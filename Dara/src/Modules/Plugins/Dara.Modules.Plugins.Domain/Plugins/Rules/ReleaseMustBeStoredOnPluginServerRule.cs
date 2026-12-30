using Dara.Modules.Plugins.Domain.FileStorageServers;

namespace Dara.Modules.Plugins.Domain.Plugins.Rules;

// the files of one plugin lie on one server
public class ReleaseMustBeStoredOnPluginServerRule : IBusinessRule
{
    private readonly FileStorageServerId _pluginServerId;
    private readonly FileStorageServerId _serverId;

    public ReleaseMustBeStoredOnPluginServerRule(FileStorageServerId pluginServerId, FileStorageServerId serverId)
    {
        _pluginServerId = pluginServerId;
        _serverId = serverId;
    }

    public string Message => "Release must be stored on the file storage server of its plugin";

    public bool IsBroken()
    {
        return _pluginServerId != _serverId;
    }
}
