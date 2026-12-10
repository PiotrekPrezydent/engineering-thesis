namespace Dara.Modules.Plugins.Domain.FileStorageServers.Rules;

// plugins added without a server need it
public class DefaultServerCannotBeRemovedRule : IBusinessRule
{
    private readonly bool _isDefault;

    public DefaultServerCannotBeRemovedRule(bool isDefault)
    {
        _isDefault = isDefault;
    }

    public string Message => "The default file storage server cannot be removed";

    public bool IsBroken()
    {
        return _isDefault;
    }
}
