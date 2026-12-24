using Dara.BuildingBlocks.Application.Commands;
using Dara.BuildingBlocks.Application.Outbound;
using Dara.Modules.Plugins.Application.Files;
using Dara.Modules.Plugins.Domain.Common;
using Dara.Modules.Plugins.Domain.FileStorageServers;

namespace Dara.Modules.Plugins.Application.FileStorageServers.Commands.RegisterStorageServer;

public class RegisterStorageServerCommandHandler : ICommandHandler<RegisterStorageServerCommand, Guid>
{
    private readonly IFileStorageServerRepository _servers;
    private readonly IFileStorageHandlers _handlers;
    private readonly IOutboundAddressPolicy _outbound;

    public RegisterStorageServerCommandHandler(IFileStorageServerRepository servers, IFileStorageHandlers handlers, IOutboundAddressPolicy outbound)
    {
        _servers = servers;
        _handlers = handlers;
        _outbound = outbound;
    }

    public async Task<Guid> HandleAsync(RegisterStorageServerCommand command)
    {
        var server = FileStorageServer.Register(new UserId(command.OwnerId), command.Name, command.ServerTypeName, command.Url, command.AuthConfig);

        // the domain knows neither the handlers of the host nor the addresses it allows
        if (!_handlers.Supports(server.ServerTypeName))
        {
            throw new UnknownFileStorageTypeException(server.ServerTypeName);
        }

        _outbound.EnsureMayBeSaved(new Uri(server.Url));

        await _servers.AddAsync(server);

        return server.Id.Value;
    }
}
