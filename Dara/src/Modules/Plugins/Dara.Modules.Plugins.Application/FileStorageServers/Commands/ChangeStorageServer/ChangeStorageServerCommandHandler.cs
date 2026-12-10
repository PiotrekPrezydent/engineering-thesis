using Dara.BuildingBlocks.Application.Commands;
using Dara.Modules.Plugins.Domain.FileStorageServers;

namespace Dara.Modules.Plugins.Application.FileStorageServers.Commands.ChangeStorageServer;

public class ChangeStorageServerCommandHandler : ICommandHandler<ChangeStorageServerCommand>
{
    private readonly IFileStorageServerRepository _servers;

    public ChangeStorageServerCommandHandler(IFileStorageServerRepository servers)
    {
        _servers = servers;
    }

    public async Task HandleAsync(ChangeStorageServerCommand command)
    {
        var server = await _servers.GetByIdAsync(new FileStorageServerId(command.ServerId));

        if (command.Name is not null)
        {
            server.Rename(command.Name);
        }

        if (command.Url is not null || command.AuthConfig is not null)
        {
            server.ChangeConnection(command.Url ?? server.Url, command.AuthConfig ?? server.AuthConfig);
        }
    }
}
