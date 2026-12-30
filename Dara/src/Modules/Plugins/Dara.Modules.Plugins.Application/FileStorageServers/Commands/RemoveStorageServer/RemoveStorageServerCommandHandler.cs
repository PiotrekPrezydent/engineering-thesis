using Dara.BuildingBlocks.Application.Commands;
using Dara.Modules.Plugins.Domain.FileStorageServers;
using Dara.Modules.Plugins.Domain.Plugins;

namespace Dara.Modules.Plugins.Application.FileStorageServers.Commands.RemoveStorageServer;

internal class RemoveStorageServerCommandHandler : ICommandHandler<RemoveStorageServerCommand>
{
    private readonly IFileStorageServerRepository _servers;
    private readonly IPluginRepository _plugins;

    public RemoveStorageServerCommandHandler(IFileStorageServerRepository servers, IPluginRepository plugins)
    {
        _servers = servers;
        _plugins = plugins;
    }

    public async Task HandleAsync(RemoveStorageServerCommand command)
    {
        var server = await _servers.GetByIdAsync(new FileStorageServerId(command.ServerId));

        server.Remove(await _plugins.CountLiveOnServerAsync(server.Id));
    }
}
