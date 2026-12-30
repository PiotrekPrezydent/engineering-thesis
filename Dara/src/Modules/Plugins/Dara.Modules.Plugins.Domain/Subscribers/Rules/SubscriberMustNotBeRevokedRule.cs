namespace Dara.Modules.Plugins.Domain.Subscribers.Rules;

public class SubscriberMustNotBeRevokedRule : IBusinessRule
{
    private readonly bool _isRevoked;

    public SubscriberMustNotBeRevokedRule(bool isRevoked)
    {
        _isRevoked = isRevoked;
    }

    public string Message => "The client was revoked";

    public bool IsBroken()
    {
        return _isRevoked;
    }
}
