using Dara.Modules.Plugins.Domain.FileStorageServers;
using Dara.Modules.Plugins.Domain.Plugins.Releases;
using Dara.Modules.Plugins.Domain.StorageServerScans.Events;
using Dara.Modules.Plugins.Domain.StorageServerScans.Rules;

namespace Dara.Modules.Plugins.Domain.StorageServerScans;

// the last scan of one file storage server and the files of the server that cannot be plugins; not a part of the server,
// because it is saved after every file and would conflict with the other changes of the server
public class StorageServerScan : Entity, IAggregateRoot
{
    // a scan takes only as many files as this list can still remember
    public const int MaxRefusedFiles = 1000;

    // one scan per server, the next one replaces the result
    public FileStorageServerId ServerId { get; private set; }

    public DateTime StartedAt { get; private set; }

    // null while the scan runs
    public DateTime? EndedAt { get; private set; }

    public bool IsRunning => EndedAt is null;

    public int AddedPluginCount { get; private set; }

    // plugins that got a new release
    public int UpdatedPluginCount { get; private set; }

    // new files nobody has decided about; after the end these are the files over the limit of one scan and the ones the
    // server did not give, the next scan tries them
    public int WaitingFileCount { get; private set; }

    // null when the scan did not fail
    public string? FailureReason { get; private set; }

    // the next scan begins after this file, so files the server never gives do not stop the others
    public string? LastTakenFileKey { get; private set; }

    // kept from scan to scan, so a bad file is read once
    public IReadOnlyList<RefusedFile> RefusedFiles => _refusedFiles.AsReadOnly();
    private List<RefusedFile> _refusedFiles;

    // ef core fills the properties
#pragma warning disable CS8618
    private StorageServerScan() { }
#pragma warning restore CS8618

    private StorageServerScan(FileStorageServerId serverId, DateTime now)
    {
        ServerId = serverId;
        StartedAt = now;
        _refusedFiles = [];
    }

    // the first scan of the server
    public static StorageServerScan Start(FileStorageServerId serverId, DateTime now)
    {
        return new StorageServerScan(serverId, now);
    }

    // also over a scan that never came to its end
    public void StartAgain(DateTime now)
    {
        StartedAt = now;
        EndedAt = null;
        AddedPluginCount = 0;
        UpdatedPluginCount = 0;
        WaitingFileCount = 0;
        FailureReason = null;
    }

    // the files to import now, out of everything the server lists; a refused file that is gone or changed is forgotten.
    // Known hashes are the releases the owner already has; the owner changes their documentation in the panel, so a new
    // documentation file beside a known plugin is not read
    public IReadOnlyList<ServerFile> TakeNewFiles(IEnumerable<ServerFile> listedFiles, IReadOnlySet<string> knownHashes, int maxFiles)
    {
        CheckRule(new StorageServerScanMustBeRunningRule(IsRunning));

        var files = listedFiles.Where(IsPluginOfTheServer).Where(f => !knownHashes.Contains(f.Hash)).ToHashSet();
        _refusedFiles.RemoveAll(r => !files.Contains(r.File));

        var newFiles = files.Except(_refusedFiles.Select(r => r.File))
            .OrderBy(f => string.CompareOrdinal(f.FileKey, LastTakenFileKey) <= 0)
            .ThenBy(f => f.FileKey, StringComparer.Ordinal)
            .ToList();
        var taken = newFiles.Take(Math.Min(maxFiles, MaxRefusedFiles - _refusedFiles.Count)).ToList();

        WaitingFileCount = newFiles.Count;
        LastTakenFileKey = taken.LastOrDefault()?.FileKey ?? LastTakenFileKey;

        return taken;
    }

    public void MarkPluginAdded()
    {
        CountFile();

        AddedPluginCount++;
    }

    public void MarkPluginUpdated()
    {
        CountFile();

        UpdatedPluginCount++;
    }

    // the file is gone or its owner already has it
    public void MarkFileSkipped()
    {
        CountFile();
    }

    // only for a file that will not be better at the next try
    public void RefuseFile(ServerFile file, string reason)
    {
        CheckRule(new RefusedFilesMustFitTheListRule(_refusedFiles.Count));

        CountFile();

        _refusedFiles.Add(RefusedFile.Create(file, reason));
    }

    public void End(DateTime now)
    {
        // no next scan would take the waiting files, so the owner has to do something
        var isFull = WaitingFileCount > 0 && _refusedFiles.Count >= MaxRefusedFiles;

        End(now, isFull ? $"The server has {MaxRefusedFiles} files that cannot be plugins, remove them to scan the other files" : null);
    }

    // the reason is shown to the owner of the server
    public void Fail(string reason, DateTime now)
    {
        End(now, reason);
    }

    private void End(DateTime now, string? failureReason)
    {
        CheckRule(new StorageServerScanMustBeRunningRule(IsRunning));

        EndedAt = now;
        FailureReason = failureReason;

        AddDomainEvent(new StorageServerScanEndedDomainEvent(ServerId));
    }

    private void CountFile()
    {
        CheckRule(new StorageServerScanMustBeRunningRule(IsRunning));
        CheckRule(new ScannedFileMustBeWaitingRule(WaitingFileCount));

        WaitingFileCount--;
    }

    // an uploaded file already belongs to the plugin it was uploaded for
    private static bool IsPluginOfTheServer(ServerFile file)
    {
        return file.FileKey.EndsWith(".dll", StringComparison.OrdinalIgnoreCase)
            && !file.FileKey.StartsWith(PluginRelease.UploadsFolder, StringComparison.OrdinalIgnoreCase);
    }
}
