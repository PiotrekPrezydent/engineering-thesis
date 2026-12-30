using Dara.BuildingBlocks.Application.Commands;
using Dara.BuildingBlocks.Application.Outbound;
using Dara.BuildingBlocks.Application.Secrets;
using Dara.Modules.Plugins.Application.FileStorageServers.InternalCommands.ScanStorageServer;
using Dara.Modules.Plugins.Domain.FileStorageServers;

namespace Dara.Modules.Plugins.Application.FileStorageServers.Commands.ChangeStorageServer;

internal class ChangeStorageServerCommandHandler : ICommandHandler<ChangeStorageServerCommand>
{
    private readonly IFileStorageServerRepository _servers;
    private readonly IOutboundAddressPolicy _outbound;
    private readonly ISecretProtector _protector;
    private readonly IInternalCommandScheduler _commandScheduler;

    public ChangeStorageServerCommandHandler(IFileStorageServerRepository servers, IOutboundAddressPolicy outbound, ISecretProtector protector,
        IInternalCommandScheduler commandScheduler)
    {
        _servers = servers;
        _outbound = outbound;
        _protector = protector;
        _commandScheduler = commandScheduler;
    }

    public async Task HandleAsync(ChangeStorageServerCommand command)
    {
        var server = await _servers.GetByIdAsync(new FileStorageServerId(command.ServerId));

        if (command.Name is not null)
        {
            server.Rename(command.Name);
        }

        // a change without new credentials still moves the saved ones to the current key of the server
        if (command.AuthConfig is null)
        {
            _protector.RenewAuthConfig(server);
        }

        if (command.Url is not null || command.AuthConfig is not null)
        {
            var authConfig = command.AuthConfig is null
                ? server.EncryptedAuthConfig
                : _protector.ProtectAuthConfig(server.OwnerId, server.Id, command.AuthConfig);
            server.ChangeConnection(command.Url ?? server.Url, authConfig);
            await _commandScheduler.EnqueueAsync(new ScanStorageServerCommand(command.ServerId));
        }

        // only a new address: a server saved before the operator closed its address can still get a new name or key
        if (command.Url is not null)
        {
            _outbound.EnsureMayBeSaved(new Uri(server.Url));
        }
    }
}
