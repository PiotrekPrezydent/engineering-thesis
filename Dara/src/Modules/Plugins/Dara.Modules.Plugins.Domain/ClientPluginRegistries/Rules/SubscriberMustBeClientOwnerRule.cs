using Dara.BuildingBlocks.Domain;
using Dara.Modules.Plugins.Domain.Common;

namespace Dara.Modules.Plugins.Domain.ClientPluginRegistries.Rules;

// subscriptions of the client's owner count, not of the person who clicks
public class SubscriberMustBeClientOwnerRule : IBuisnessRule
{
    private readonly UserId _ownerId;
    private readonly UserId _subscriberId;

    public SubscriberMustBeClientOwnerRule(UserId ownerId, UserId subscriberId)
    {
        _ownerId = ownerId;
        _subscriberId = subscriberId;
    }

    public string Message => "Subscriptions must be those of the client's owner";

    public bool IsBroken()
    {
        return _ownerId != _subscriberId;
    }
}
