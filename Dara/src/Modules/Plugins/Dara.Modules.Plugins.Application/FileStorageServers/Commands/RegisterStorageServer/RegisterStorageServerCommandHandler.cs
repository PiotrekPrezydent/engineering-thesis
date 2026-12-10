using Dara.BuildingBlocks.Application.Commands;
using Dara.Modules.Plugins.Application.Files;
using Dara.Modules.Plugins.Domain.Common;
using Dara.Modules.Plugins.Domain.FileStorageServers;

namespace Dara.Modules.Plugins.Application.FileStorageServers.Commands.RegisterStorageServer;

public class RegisterStorageServerCommandHandler : ICommandHandler<RegisterStorageServerCommand, Guid>
{
    private readonly IFileStorageServerRepository _servers;
    private readonly IFileStorageHandlers _handlers;

    public RegisterStorageServerCommandHandler(IFileStorageServerRepository servers, IFileStorageHandlers handlers)
    {
        _servers = servers;
        _handlers = handlers;
    }

    public async Task<Guid> HandleAsync(RegisterStorageServerCommand command)
    {
        var server = FileStorageServer.Register(new UserId(command.OwnerId), command.Name, command.ServerTypeName, command.Url, command.AuthConfig);

        // the domain does not know the handlers of the host
        if (!_handlers.Supports(server.ServerTypeName))
        {
            throw new UnknownFileStorageTypeException(server.ServerTypeName);
        }

        await _servers.AddAsync(server);

        return server.Id.Value;
    }
}
