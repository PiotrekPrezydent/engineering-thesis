using Dara.BuildingBlocks.Application.Commands;
using Dara.Modules.Plugins.Application.Files;
using Dara.Modules.Plugins.Application.FileStorageServers.InternalCommands.EndStorageServerScan;
using Dara.Modules.Plugins.Application.FileStorageServers.InternalCommands.ImportServerFile;
using Dara.Modules.Plugins.Application.Options;
using Dara.Modules.Plugins.Application.Releases;
using Dara.Modules.Plugins.Domain.FileStorageServers;
using Dara.Modules.Plugins.Domain.Plugins;
using Dara.Modules.Plugins.Domain.StorageServerScans;
using Microsoft.Extensions.Logging;

namespace Dara.Modules.Plugins.Application.FileStorageServers.InternalCommands.ScanStorageServer;

internal class ScanStorageServerCommandHandler : ICommandHandler<ScanStorageServerCommand>
{
    private const string UnknownTypeReason = "This type of file storage server is not supported any more";
    private const string NoListReason = "The server gave no list of its files, check that it works and that its address and credentials are right";

    private readonly IFileStorageServerRepository _servers;
    private readonly IStorageServerScanRepository _scans;
    private readonly IPluginRepository _plugins;
    private readonly ReleaseFileStorage _files;
    private readonly IInternalCommandScheduler _commandScheduler;
    private readonly PluginsOptions _options;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<ScanStorageServerCommandHandler> _logger;

    public ScanStorageServerCommandHandler(IFileStorageServerRepository servers, IStorageServerScanRepository scans, IPluginRepository plugins,
        ReleaseFileStorage files, IInternalCommandScheduler commandScheduler, PluginsOptions options, TimeProvider timeProvider,
        ILogger<ScanStorageServerCommandHandler> logger)
    {
        _servers = servers;
        _scans = scans;
        _plugins = plugins;
        _files = files;
        _commandScheduler = commandScheduler;
        _options = options;
        _timeProvider = timeProvider;
        _logger = logger;
    }

    public async Task HandleAsync(ScanStorageServerCommand command)
    {
        var server = await _servers.GetByIdAsync(new FileStorageServerId(command.ServerId));
        var now = _timeProvider.GetUtcNow().UtcDateTime;

        // it may be queued more than once, also by two hosts
        if (!server.IsScanDue(now, _options.StorageServerScanCooldown))
        {
            return;
        }

        server.MarkScanned(now);
        var scan = await StartScanAsync(server.Id, now);

        IReadOnlyList<StoredFile> files;
        try
        {
            files = await _files.ListAsync(server);
        }
        catch (Exception exception) when (exception is FileStorageUnavailableException or UnknownFileStorageTypeException)
        {
            // no retry, the next scan asks again
            _logger.LogWarning(exception, "FILE STORAGE SERVER {ServerId} WAS NOT SCANNED", command.ServerId);
            scan.Fail(exception is UnknownFileStorageTypeException ? UnknownTypeReason : NoListReason, _timeProvider.GetUtcNow().UtcDateTime);
            return;
        }

        // removed plugins too, so a plugin the owner removed does not come back with the same file
        var ownerPlugins = await _plugins.GetByOwnerOnServerAsync(server.Id, server.OwnerId);
        var knownHashes = ownerPlugins.SelectMany(p => p.Releases).Select(r => r.Hash).ToHashSet(StringComparer.OrdinalIgnoreCase);

        var newFiles = scan.TakeNewFiles(ToServerFiles(files), knownHashes, _options.MaxImportsPerScan);
        if (scan.WaitingFileCount > newFiles.Count)
        {
            _logger.LogWarning("FILE STORAGE SERVER {ServerId} HAS {FileCount} NEW FILES, THIS SCAN TAKES {TakenFileCount}",
                command.ServerId, scan.WaitingFileCount, newFiles.Count);
        }

        foreach (var file in newFiles)
        {
            await _commandScheduler.EnqueueAsync(new ImportServerFileCommand(command.ServerId, file.FileKey, file.Hash, file.DocumentationHash));
        }

        // runs after the last import, the commands of one server keep their order
        await _commandScheduler.EnqueueAsync(new EndStorageServerScanCommand(command.ServerId));
    }

    private async Task<StorageServerScan> StartScanAsync(FileStorageServerId serverId, DateTime now)
    {
        var scan = await _scans.FindAsync(serverId);
        if (scan is not null)
        {
            scan.StartAgain(now);
            return scan;
        }

        scan = StorageServerScan.Start(serverId, now);
        await _scans.AddAsync(scan);
        return scan;
    }

    // every file with the documentation that lies next to it
    private static IEnumerable<ServerFile> ToServerFiles(IReadOnlyList<StoredFile> files)
    {
        var hashes = files.ToLookup(f => f.FileKey, f => f.Hash);
        return files.Select(f => new ServerFile(f.FileKey, f.Hash, hashes[PluginDocumentationFile.KeyFor(f.FileKey)].FirstOrDefault()));
    }
}
