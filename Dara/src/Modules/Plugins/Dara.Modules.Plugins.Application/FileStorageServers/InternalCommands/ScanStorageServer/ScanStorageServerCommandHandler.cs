using Dara.BuildingBlocks.Application.Commands;
using Dara.Modules.Plugins.Application.Files;
using Dara.Modules.Plugins.Application.FileStorageServers.InternalCommands.ImportServerFile;
using Dara.Modules.Plugins.Application.Options;
using Dara.Modules.Plugins.Domain.FileStorageServers;
using Dara.Modules.Plugins.Domain.Plugins;
using Dara.Modules.Plugins.Domain.Plugins.Releases;
using Microsoft.Extensions.Logging;

namespace Dara.Modules.Plugins.Application.FileStorageServers.InternalCommands.ScanStorageServer;

public class ScanStorageServerCommandHandler : ICommandHandler<ScanStorageServerCommand>
{
    private readonly IFileStorageServerRepository _servers;
    private readonly IPluginRepository _plugins;
    private readonly ReleaseFileStorage _files;
    private readonly IInternalCommandScheduler _commandScheduler;
    private readonly PluginsOptions _options;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<ScanStorageServerCommandHandler> _logger;

    public ScanStorageServerCommandHandler(IFileStorageServerRepository servers, IPluginRepository plugins, ReleaseFileStorage files,
        IInternalCommandScheduler commandScheduler, PluginsOptions options, TimeProvider timeProvider, ILogger<ScanStorageServerCommandHandler> logger)
    {
        _servers = servers;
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

        // requests before the first scan may have queued it more than once
        if (!server.IsScanDue(now, _options.StorageServerScanInterval))
        {
            return;
        }

        server.MarkScanned(now);

        IReadOnlyList<StoredFile> files;
        try
        {
            files = await _files.ListAsync(server);
        }
        catch (Exception exception) when (exception is FileStorageUnavailableException or UnknownFileStorageTypeException)
        {
            // no retry, the next request after the interval scans again
            _logger.LogWarning(exception, "FILE STORAGE SERVER {ServerId} WAS NOT SCANNED", command.ServerId);
            return;
        }

        // removed plugins too, so a plugin the owner removed does not come back with the same file
        var ownerPlugins = await _plugins.GetByOwnerOnServerAsync(server.Id, server.OwnerId);
        var knownHashes = ownerPlugins.SelectMany(p => p.Releases).Select(r => r.Hash).ToHashSet(StringComparer.OrdinalIgnoreCase);

        var newFiles = files.Where(IsPluginOfTheServer).Where(f => !knownHashes.Contains(f.Hash)).ToList();
        if (newFiles.Count > _options.MaxImportsPerScan)
        {
            _logger.LogWarning("FILE STORAGE SERVER {ServerId} HAS {FileCount} NEW FILES, THIS SCAN TAKES {MaxImports}",
                command.ServerId, newFiles.Count, _options.MaxImportsPerScan);
        }

        foreach (var file in newFiles.Take(_options.MaxImportsPerScan))
        {
            await _commandScheduler.EnqueueAsync(new ImportServerFileCommand(command.ServerId, file.FileKey));
        }
    }

    // an uploaded file already belongs to the plugin it was uploaded for
    private static bool IsPluginOfTheServer(StoredFile file)
    {
        return file.FileKey.EndsWith(".dll", StringComparison.OrdinalIgnoreCase)
            && !file.FileKey.StartsWith(PluginRelease.UploadsFolder, StringComparison.OrdinalIgnoreCase);
    }
}
