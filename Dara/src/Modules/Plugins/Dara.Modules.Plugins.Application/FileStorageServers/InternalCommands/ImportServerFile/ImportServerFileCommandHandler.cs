using System.Text.Json;
using Dara.BuildingBlocks.Application.Commands;
using Dara.BuildingBlocks.Domain.Exceptions;
using Dara.Modules.Plugins.Application.Files;
using Dara.Modules.Plugins.Application.Releases;
using Dara.Modules.Plugins.Domain.FileStorageServers;
using Dara.Modules.Plugins.Domain.Plugins;
using Dara.Modules.Plugins.Domain.Plugins.Documentation;
using Dara.Modules.Plugins.Domain.Plugins.Releases;
using Microsoft.Extensions.Logging;

namespace Dara.Modules.Plugins.Application.FileStorageServers.InternalCommands.ImportServerFile;

// a file that cannot be a plugin is only logged, the other files of the scan go on and the next scan tries it again
public class ImportServerFileCommandHandler : ICommandHandler<ImportServerFileCommand>
{
    private readonly IFileStorageServerRepository _servers;
    private readonly IPluginRepository _plugins;
    private readonly IPluginAssemblyReader _reader;
    private readonly ReleaseFileStorage _files;
    private readonly ILogger<ImportServerFileCommandHandler> _logger;
    private readonly TimeProvider _timeProvider;

    public ImportServerFileCommandHandler(IFileStorageServerRepository servers, IPluginRepository plugins, IPluginAssemblyReader reader,
        ReleaseFileStorage files, ILogger<ImportServerFileCommandHandler> logger, TimeProvider timeProvider)
    {
        _servers = servers;
        _plugins = plugins;
        _reader = reader;
        _files = files;
        _logger = logger;
        _timeProvider = timeProvider;
    }

    public async Task HandleAsync(ImportServerFileCommand command)
    {
        var server = await _servers.GetByIdAsync(new FileStorageServerId(command.ServerId));
        if (server.IsRemoved)
        {
            return;
        }

        byte[]? assembly;
        Plugin? plugin;
        try
        {
            assembly = await _files.ReadAsync(server, command.FileKey);
            plugin = assembly is null ? null : await ImportAsync(server, command.FileKey, assembly);
        }
        catch (Exception exception) when (exception is FileStorageUnavailableException or UnknownFileStorageTypeException
                                              or PluginAssemblyRejectedException or BusinessRuleValidationException or JsonException)
        {
            _logger.LogWarning(exception, "FILE {FileKey} OF FILE STORAGE SERVER {ServerId} WAS NOT IMPORTED", command.FileKey, command.ServerId);
            return;
        }

        // the server may replace its own file at any time, so a release keeps a copy like every uploaded file; a failed copy
        // fails the command, so no release is saved without a file
        if (plugin is not null)
        {
            await _files.UploadAsync(plugin, plugin.CurrentRelease, assembly!);
        }
    }

    // null when the owner already has the file
    private async Task<Plugin?> ImportAsync(FileStorageServer server, string fileKey, byte[] assembly)
    {
        var contents = _reader.ReadOrThrow(assembly);
        var ownerPlugins = await _plugins.GetByOwnerOnServerAsync(server.Id, server.OwnerId);
        if (ownerPlugins.SelectMany(p => p.Releases).Any(r => r.Hash == contents.Hash))
        {
            return null;
        }

        var documentation = await ReadDocumentationAsync(server, fileKey);
        var now = _timeProvider.GetUtcNow().UtcDateTime;
        var name = Path.GetFileNameWithoutExtension(fileKey);

        var plugin = ownerPlugins.FirstOrDefault(p => !p.IsRemoved && string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase));
        if (plugin is not null)
        {
            plugin.UploadRelease(server, contents, now, documentation);
            return plugin;
        }

        plugin = Plugin.Create(server, server.OwnerId, ownerPlugins, name, null, contents, now, documentation);
        await _plugins.AddAsync(plugin);
        return plugin;
    }

    // null without the file, then a new release keeps what people wrote about the previous one
    private async Task<IReadOnlyList<MethodDocumentation>?> ReadDocumentationAsync(FileStorageServer server, string fileKey)
    {
        var content = await _files.ReadAsync(server, PluginDocumentationFile.KeyFor(fileKey));
        return content is null ? null : PluginDocumentationFile.Read(content).Methods;
    }
}
