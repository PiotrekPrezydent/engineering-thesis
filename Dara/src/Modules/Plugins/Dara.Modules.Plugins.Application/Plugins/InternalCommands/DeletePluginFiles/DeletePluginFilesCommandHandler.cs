using Dara.BuildingBlocks.Application.Commands;
using Dara.Modules.Plugins.Application.Files;
using Dara.Modules.Plugins.Domain.Plugins;
using Microsoft.Extensions.Logging;

namespace Dara.Modules.Plugins.Application.Plugins.InternalCommands.DeletePluginFiles;

// a server that does not answer fails the command, which is retried for as long as the attempts of this module last
// (about a day) and then parked, so it can be put back when the server works again; a server type without a handler can
// never be reached, so it is only logged
internal class DeletePluginFilesCommandHandler : ICommandHandler<DeletePluginFilesCommand>
{
    private readonly IPluginRepository _plugins;
    private readonly ReleaseFileStorage _files;
    private readonly ILogger<DeletePluginFilesCommandHandler> _logger;

    public DeletePluginFilesCommandHandler(IPluginRepository plugins, ReleaseFileStorage files, ILogger<DeletePluginFilesCommandHandler> logger)
    {
        _plugins = plugins;
        _files = files;
        _logger = logger;
    }

    public async Task HandleAsync(DeletePluginFilesCommand command)
    {
        var plugin = await _plugins.GetByIdAsync(new PluginId(command.PluginId));

        // the row stays as removed, a plugin never comes back, so this only guards a wrong command
        if (!plugin.IsRemoved)
        {
            return;
        }

        try
        {
            await _files.DeleteReleaseFilesAsync(plugin);
        }
        catch (UnknownFileStorageTypeException exception)
        {
            _logger.LogWarning(exception, "FILES OF REMOVED PLUGIN {PluginId} WERE NOT DELETED", command.PluginId);
        }
    }
}
