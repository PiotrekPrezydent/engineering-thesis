namespace Dara.Modules.Plugins.Domain.StorageServerScans.Rules;

// every new file of a scan is counted once
public class ScannedFileMustBeWaitingRule : IBusinessRule
{
    private readonly int _waitingFileCount;

    public ScannedFileMustBeWaitingRule(int waitingFileCount)
    {
        _waitingFileCount = waitingFileCount;
    }

    public string Message => "The scan of the file storage server has no more files to import";

    public bool IsBroken()
    {
        return _waitingFileCount <= 0;
    }
}
