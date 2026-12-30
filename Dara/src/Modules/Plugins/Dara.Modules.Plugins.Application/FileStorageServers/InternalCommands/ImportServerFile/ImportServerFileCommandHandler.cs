using System.Text.Json;
using Dara.BuildingBlocks.Application.Commands;
using Dara.BuildingBlocks.Domain.Exceptions;
using Dara.Modules.Plugins.Application.Files;
using Dara.Modules.Plugins.Application.Plugins.InternalCommands.DeleteUnusedReleaseFile;
using Dara.Modules.Plugins.Application.Releases;
using Dara.Modules.Plugins.Domain.FileStorageServers;
using Dara.Modules.Plugins.Domain.Plugins;
using Dara.Modules.Plugins.Domain.Plugins.Documentation;
using Dara.Modules.Plugins.Domain.StorageServerScans;
using Microsoft.Extensions.Logging;

namespace Dara.Modules.Plugins.Application.FileStorageServers.InternalCommands.ImportServerFile;

// a file that cannot be a plugin is refused until it changes, a file the server does not give now waits for the next scan;
// neither fails the command, so the other files of the scan go on
internal class ImportServerFileCommandHandler : ICommandHandler<ImportServerFileCommand>
{
    private readonly IFileStorageServerRepository _servers;
    private readonly IStorageServerScanRepository _scans;
    private readonly IPluginRepository _plugins;
    private readonly IPluginAssemblyReader _reader;
    private readonly ReleaseFileStorage _files;
    private readonly IInternalCommandScheduler _commandScheduler;
    private readonly ILogger<ImportServerFileCommandHandler> _logger;
    private readonly TimeProvider _timeProvider;

    public ImportServerFileCommandHandler(IFileStorageServerRepository servers, IStorageServerScanRepository scans, IPluginRepository plugins,
        IPluginAssemblyReader reader, ReleaseFileStorage files, IInternalCommandScheduler commandScheduler,
        ILogger<ImportServerFileCommandHandler> logger, TimeProvider timeProvider)
    {
        _servers = servers;
        _scans = scans;
        _plugins = plugins;
        _reader = reader;
        _files = files;
        _commandScheduler = commandScheduler;
        _logger = logger;
        _timeProvider = timeProvider;
    }

    public async Task HandleAsync(ImportServerFileCommand command)
    {
        var server = await _servers.GetByIdAsync(new FileStorageServerId(command.ServerId));
        var scan = await _scans.FindAsync(server.Id);

        // the scan of a command that waited too long is over
        if (server.IsRemoved || scan is not { IsRunning: true })
        {
            return;
        }

        try
        {
            await ImportAsync(server, scan, command.FileKey);
        }
        catch (Exception exception) when (RefusalReasonOf(exception) is { } reason)
        {
            _logger.LogWarning(exception, "FILE {FileKey} OF FILE STORAGE SERVER {ServerId} CANNOT BE A PLUGIN", command.FileKey, command.ServerId);
            scan.RefuseFile(new ServerFile(command.FileKey, command.Hash, command.DocumentationHash), reason);
        }
        catch (Exception exception) when (exception is FileStorageUnavailableException or UnknownFileStorageTypeException)
        {
            _logger.LogWarning(exception, "FILE {FileKey} OF FILE STORAGE SERVER {ServerId} WAS NOT IMPORTED", command.FileKey, command.ServerId);
        }
    }

    // null when the file is not to blame. The texts are shown to the owner of the server, a message comes from here only when it
    // is written by Dara
    private static string? RefusalReasonOf(Exception exception)
    {
        return exception switch
        {
            PluginAssemblyRejectedException or BusinessRuleValidationException => exception.Message,
            JsonException => "The documentation file next to it has a wrong format",
            ServerFileTooLargeException => "The file or its documentation is too large",
            FileTooLargeForStorageException => "The server takes no copy of a file this large",
            _ => null
        };
    }

    private async Task ImportAsync(FileStorageServer server, StorageServerScan scan, string fileKey)
    {
        var assembly = await _files.ReadAsync(server, fileKey);
        if (assembly is null)
        {
            scan.MarkFileSkipped();
            return;
        }

        var contents = _reader.ReadOrThrow(assembly);
        var ownerPlugins = await _plugins.GetByOwnerOnServerAsync(server.Id, server.OwnerId);
        if (ownerPlugins.SelectMany(p => p.Releases).Any(r => r.Hash == contents.Hash))
        {
            scan.MarkFileSkipped();
            return;
        }

        var documentation = await ReadDocumentationAsync(server, fileKey);
        var now = _timeProvider.GetUtcNow().UtcDateTime;
        var name = Path.GetFileNameWithoutExtension(fileKey);

        var plugin = ownerPlugins.FirstOrDefault(p => !p.IsRemoved && string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase));
        if (plugin is not null)
        {
            plugin.UploadRelease(server, contents, now, documentation);
            await CopyAsync(plugin, assembly);
            scan.MarkPluginUpdated();
            return;
        }

        plugin = Plugin.Create(server, server.OwnerId, ownerPlugins, name, null, contents, now, documentation);
        await CopyAsync(plugin, assembly);
        await _plugins.AddAsync(plugin);
        scan.MarkPluginAdded();
    }

    // null without the file, then a new release keeps what people wrote about the previous one
    private async Task<IReadOnlyList<MethodDocumentation>?> ReadDocumentationAsync(FileStorageServer server, string fileKey)
    {
        var content = await _files.ReadAsync(server, PluginDocumentationFile.KeyFor(fileKey));
        return content is null ? null : PluginDocumentationFile.Read(content).Methods;
    }

    // the server may replace its own file at any time, so a release keeps a copy like every uploaded file; without the copy
    // the release is not saved, and what the server may have of it goes
    private async Task CopyAsync(Plugin plugin, byte[] assembly)
    {
        var release = plugin.CurrentRelease;
        try
        {
            await _files.UploadAsync(plugin, release, assembly);
        }
        catch (Exception exception) when (exception is FileStorageUnavailableException or FileTooLargeForStorageException)
        {
            _plugins.Discard(plugin);
            await _commandScheduler.EnqueueAsync(new DeleteUnusedReleaseFileCommand(plugin.ServerId.Value, release.FileKey));
            throw;
        }
    }
}
