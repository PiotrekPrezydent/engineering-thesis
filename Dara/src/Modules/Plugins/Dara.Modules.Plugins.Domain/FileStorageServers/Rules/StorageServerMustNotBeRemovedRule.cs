namespace Dara.Modules.Plugins.Domain.FileStorageServers.Rules;

// a removed server takes no changes and no new files
public class StorageServerMustNotBeRemovedRule : IBusinessRule
{
    private readonly bool _isRemoved;

    public StorageServerMustNotBeRemovedRule(bool isRemoved)
    {
        _isRemoved = isRemoved;
    }

    public string Message => "File storage server was removed";

    public bool IsBroken()
    {
        return _isRemoved;
    }
}
