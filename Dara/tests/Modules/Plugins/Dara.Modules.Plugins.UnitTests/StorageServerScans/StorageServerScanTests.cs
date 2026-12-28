using Dara.Modules.Plugins.Domain.FileStorageServers;
using Dara.Modules.Plugins.Domain.StorageServerScans;

namespace Dara.Modules.Plugins.UnitTests.StorageServerScans;

public class StorageServerScanTests
{
    private const int AsManyAsPossible = int.MaxValue;

    private static readonly DateTime Now = new(2026, 12, 28, 12, 0, 0, DateTimeKind.Utc);

    // the list of bad files has 1000 places, so a scan of 1001 takes no file it could not remember
    [Fact]
    public void ScanWithoutPlaceForMoreBadFilesTellsTheOwnerWhatToDo()
    {
        var scan = StorageServerScan.Start(new FileStorageServerId(Guid.NewGuid()), Now);

        var taken = scan.TakeNewFiles(Files(1001), new HashSet<string>(), AsManyAsPossible);
        Assert.Equal(1000, taken.Count);
        foreach (var file in taken)
            scan.RefuseFile(file, "not a plugin");
        scan.End(Now);

        Assert.Equal(1, scan.WaitingFileCount);
        Assert.NotNull(scan.FailureReason);

        scan.StartAgain(Now);
        Assert.Empty(scan.TakeNewFiles(Files(1001), new HashSet<string>(), AsManyAsPossible));
    }

    // the server may list its files in any order
    [Fact]
    public void NextScanBeginsAfterTheLastTakenFileAndThenFromTheBeginning()
    {
        var scan = StorageServerScan.Start(new FileStorageServerId(Guid.NewGuid()), Now);
        var files = Files(3).Reverse().ToList();
        Assert.Equal(["file-0000.dll", "file-0001.dll"], Take(2));

        // the server gave none of them
        scan.End(Now);
        scan.StartAgain(Now);

        Assert.Equal(["file-0002.dll", "file-0000.dll"], Take(2));

        IEnumerable<string> Take(int count) => scan.TakeNewFiles(files, new HashSet<string>(), count).Select(f => f.FileKey);
    }

    private static IEnumerable<ServerFile> Files(int count)
    {
        return Enumerable.Range(0, count).Select(i => new ServerFile($"file-{i:0000}.dll", $"hash-{i}", null)).ToList();
    }
}
