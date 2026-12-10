namespace Dara.Modules.Plugins.Domain.FileStorageServers.Rules;

// clients still download the files of these plugins
public class ServerWithPluginsCannotBeRemovedRule : IBusinessRule
{
    private readonly int _livePluginCount;

    public ServerWithPluginsCannotBeRemovedRule(int livePluginCount)
    {
        _livePluginCount = livePluginCount;
    }

    public string Message => $"File storage server still has plugins: {_livePluginCount}";

    public bool IsBroken()
    {
        return _livePluginCount > 0;
    }
}
