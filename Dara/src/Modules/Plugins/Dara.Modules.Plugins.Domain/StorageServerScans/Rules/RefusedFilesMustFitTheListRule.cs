namespace Dara.Modules.Plugins.Domain.StorageServerScans.Rules;

// the files are somebody else's, so without a limit the list would grow as they like
public class RefusedFilesMustFitTheListRule : IBusinessRule
{
    private readonly int _refusedFileCount;

    public RefusedFilesMustFitTheListRule(int refusedFileCount)
    {
        _refusedFileCount = refusedFileCount;
    }

    public string Message => $"At most {StorageServerScan.MaxRefusedFiles} refused files of a file storage server are remembered";

    public bool IsBroken()
    {
        return _refusedFileCount >= StorageServerScan.MaxRefusedFiles;
    }
}
