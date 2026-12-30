namespace Dara.Modules.Plugins.Domain.StorageServerScans.Rules;

// the result of a scan does not change after its end
public class StorageServerScanMustBeRunningRule : IBusinessRule
{
    private readonly bool _isRunning;

    public StorageServerScanMustBeRunningRule(bool isRunning)
    {
        _isRunning = isRunning;
    }

    public string Message => "The scan of the file storage server has ended";

    public bool IsBroken()
    {
        return !_isRunning;
    }
}
