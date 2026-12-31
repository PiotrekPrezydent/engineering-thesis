using Dara.Modules.Plugins.Domain.FileStorageServers;
using Dara.Modules.Plugins.Domain.StorageServerScans;
using Dara.Modules.Plugins.Domain.StorageServerScans.Rules;
using static Dara.Testing.BusinessRuleAssert;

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
        AssertBroken<RefusedFilesMustFitTheListRule>(() => scan.RefuseFile(Files(1001).Last(), "not a plugin"));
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

    [Fact]
    public void ScanCountsOnlyTheFilesItFound()
    {
        var scan = StorageServerScan.Start(new FileStorageServerId(Guid.NewGuid()), Now);
        scan.TakeNewFiles(Files(2), new HashSet<string>(), AsManyAsPossible);
        scan.MarkPluginAdded();
        scan.MarkPluginUpdated();

        AssertBroken<ScannedFileMustBeWaitingRule>(() => scan.MarkPluginAdded());

        Assert.Equal((1, 1, 0), (scan.AddedPluginCount, scan.UpdatedPluginCount, scan.WaitingFileCount));
    }

    // the owner already got the result
    [Fact]
    public void EndedScanDoesNotChange()
    {
        var scan = StorageServerScan.Start(new FileStorageServerId(Guid.NewGuid()), Now);
        scan.TakeNewFiles(Files(1), new HashSet<string>(), AsManyAsPossible);
        scan.Fail("the server does not answer", Now);

        AssertBroken<StorageServerScanMustBeRunningRule>(() => scan.TakeNewFiles(Files(1), new HashSet<string>(), AsManyAsPossible));
        AssertBroken<StorageServerScanMustBeRunningRule>(() => scan.MarkPluginAdded());
        AssertBroken<StorageServerScanMustBeRunningRule>(() => scan.End(Now.AddMinutes(1)));

        Assert.Equal(("the server does not answer", Now), (scan.FailureReason, scan.EndedAt));
    }

    // the reason has names from the file, and half of a character is no text
    [Theory]
    [InlineData(499, 499)]
    [InlineData(498, 500)]
    public void LongReasonIsCutBetweenCharacters(int lettersBeforeTheEmoji, int length)
    {
        var scan = StorageServerScan.Start(new FileStorageServerId(Guid.NewGuid()), Now);
        var file = Assert.Single(scan.TakeNewFiles(Files(1), new HashSet<string>(), AsManyAsPossible));

        scan.RefuseFile(file, new string('a', lettersBeforeTheEmoji) + "\U0001F4A1 and more");

        var reason = Assert.Single(scan.RefusedFiles).Reason;
        Assert.Equal(length, reason.Length);
        Assert.False(char.IsHighSurrogate(reason[^1]));
    }

    private static IEnumerable<ServerFile> Files(int count)
    {
        return Enumerable.Range(0, count).Select(i => new ServerFile($"file-{i:0000}.dll", $"hash-{i}", null)).ToList();
    }
}
