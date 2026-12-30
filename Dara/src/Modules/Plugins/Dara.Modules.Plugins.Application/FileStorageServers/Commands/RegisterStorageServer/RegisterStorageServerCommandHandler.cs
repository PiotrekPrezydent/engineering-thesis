using Dara.BuildingBlocks.Application.Commands;
using Dara.BuildingBlocks.Application.Outbound;
using Dara.BuildingBlocks.Application.Secrets;
using Dara.Modules.Plugins.Application.Files;
using Dara.Modules.Plugins.Application.FileStorageServers.InternalCommands.ScanStorageServer;
using Dara.Modules.Plugins.Domain.Common;
using Dara.Modules.Plugins.Domain.FileStorageServers;

namespace Dara.Modules.Plugins.Application.FileStorageServers.Commands.RegisterStorageServer;

internal class RegisterStorageServerCommandHandler : ICommandHandler<RegisterStorageServerCommand, Guid>
{
    private readonly IFileStorageServerRepository _servers;
    private readonly IFileStorageHandlers _handlers;
    private readonly IOutboundAddressPolicy _outbound;
    private readonly ISecretProtector _protector;
    private readonly IInternalCommandScheduler _commandScheduler;

    public RegisterStorageServerCommandHandler(IFileStorageServerRepository servers, IFileStorageHandlers handlers, IOutboundAddressPolicy outbound,
        ISecretProtector protector, IInternalCommandScheduler commandScheduler)
    {
        _servers = servers;
        _handlers = handlers;
        _outbound = outbound;
        _protector = protector;
        _commandScheduler = commandScheduler;
    }

    public async Task<Guid> HandleAsync(RegisterStorageServerCommand command)
    {
        var ownerId = new UserId(command.OwnerId);
        var id = new FileStorageServerId(Guid.NewGuid());
        var server = FileStorageServer.Register(id, ownerId, command.Name, command.ServerTypeName, command.Url,
            _protector.ProtectAuthConfig(ownerId, id, command.AuthConfig));

        // the domain knows neither the handlers of the host nor the addresses it allows
        if (!_handlers.Supports(server.ServerTypeName))
        {
            throw new UnknownFileStorageTypeException(server.ServerTypeName);
        }

        _outbound.EnsureMayBeSaved(new Uri(server.Url));

        await _servers.AddAsync(server);
        await _commandScheduler.EnqueueAsync(new ScanStorageServerCommand(server.Id.Value));

        return server.Id.Value;
    }
}
