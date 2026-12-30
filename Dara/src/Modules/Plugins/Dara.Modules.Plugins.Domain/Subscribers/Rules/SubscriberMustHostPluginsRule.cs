using Dara.BuildingBlocks.Domain;

namespace Dara.Modules.Plugins.Domain.Subscribers.Rules;

public class SubscriberMustHostPluginsRule : IBusinessRule
{
    private readonly bool _hostsPlugins;

    public SubscriberMustHostPluginsRule(bool hostsPlugins)
    {
        _hostsPlugins = hostsPlugins;
    }

    public string Message => "The client is not a plugin host";

    public bool IsBroken()
    {
        return !_hostsPlugins;
    }
}
