using Dara.BuildingBlocks.Application.Commands;
using Dara.Modules.Plugins.Application.Files;
using Dara.Modules.Plugins.Domain.FileStorageServers;
using Dara.Modules.Plugins.Domain.Plugins;
using Microsoft.Extensions.Logging;

namespace Dara.Modules.Plugins.Application.Plugins.InternalCommands.DeleteUnusedReleaseFile;

// every release has a file key of its own, so no other upload can be waiting to save a release with this one; a server that
// does not answer fails the command, which is retried like the other commands of the module
internal class DeleteUnusedReleaseFileCommandHandler : ICommandHandler<DeleteUnusedReleaseFileCommand>
{
    private readonly IPluginRepository _plugins;
    private readonly IFileStorageServerRepository _servers;
    private readonly ReleaseFileStorage _files;
    private readonly ILogger<DeleteUnusedReleaseFileCommandHandler> _logger;

    public DeleteUnusedReleaseFileCommandHandler(IPluginRepository plugins, IFileStorageServerRepository servers, ReleaseFileStorage files,
        ILogger<DeleteUnusedReleaseFileCommandHandler> logger)
    {
        _plugins = plugins;
        _servers = servers;
        _files = files;
        _logger = logger;
    }

    public async Task HandleAsync(DeleteUnusedReleaseFileCommand command)
    {
        // a save may have worked although its answer was lost
        var serverId = new FileStorageServerId(command.ServerId);
        if (await _plugins.HasReleaseFileAsync(serverId, command.FileKey))
        {
            return;
        }

        try
        {
            await _files.DeleteAsync(await _servers.GetByIdAsync(serverId), command.FileKey);
        }
        catch (UnknownFileStorageTypeException exception)
        {
            _logger.LogWarning(exception, "UNUSED FILE {FileKey} OF FILE STORAGE SERVER {ServerId} WAS NOT DELETED", command.FileKey, command.ServerId);
        }
    }
}
