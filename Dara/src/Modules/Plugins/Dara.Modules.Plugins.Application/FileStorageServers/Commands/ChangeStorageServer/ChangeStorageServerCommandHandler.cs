using Dara.BuildingBlocks.Application.Commands;
using Dara.BuildingBlocks.Application.Outbound;
using Dara.Modules.Plugins.Domain.FileStorageServers;

namespace Dara.Modules.Plugins.Application.FileStorageServers.Commands.ChangeStorageServer;

public class ChangeStorageServerCommandHandler : ICommandHandler<ChangeStorageServerCommand>
{
    private readonly IFileStorageServerRepository _servers;
    private readonly IOutboundAddressPolicy _outbound;

    public ChangeStorageServerCommandHandler(IFileStorageServerRepository servers, IOutboundAddressPolicy outbound)
    {
        _servers = servers;
        _outbound = outbound;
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

        // only a new address: a server saved before the operator closed its address can still get a new name or key
        if (command.Url is not null)
        {
            _outbound.EnsureMayBeSaved(new Uri(server.Url));
        }
    }
}
