using Dara.BuildingBlocks.Application.Commands;
using Dara.Modules.Plugins.Application.FileStorageServers.InternalCommands.ScanStorageServer;
using Dara.Modules.Plugins.Application.Options;
using Dara.Modules.Plugins.Domain.FileStorageServers;

namespace Dara.Modules.Plugins.Application.FileStorageServers.Commands.RequestStorageServerScan;

// the server itself is not changed here, so two requests at once never conflict; the queued command checks the time again
internal class RequestStorageServerScanCommandHandler : ICommandHandler<RequestStorageServerScanCommand>
{
    private readonly IFileStorageServerRepository _servers;
    private readonly IInternalCommandScheduler _commandScheduler;
    private readonly PluginsOptions _options;
    private readonly TimeProvider _timeProvider;

    public RequestStorageServerScanCommandHandler(IFileStorageServerRepository servers, IInternalCommandScheduler commandScheduler,
        PluginsOptions options, TimeProvider timeProvider)
    {
        _servers = servers;
        _commandScheduler = commandScheduler;
        _options = options;
        _timeProvider = timeProvider;
    }

    public async Task HandleAsync(RequestStorageServerScanCommand command)
    {
        var now = _timeProvider.GetUtcNow().UtcDateTime;

        FileStorageServer server;
        if (command.ServerId is { } serverId)
        {
            server = await _servers.GetByIdAsync(new FileStorageServerId(serverId));
            server.EnsureMayBeScanned(now, _options.StorageServerScanCooldown);
        }
        else
        {
            server = await _servers.GetDefaultAsync();
            if (!server.IsScanDue(now, _options.StorageServerScanInterval))
            {
                return;
            }
        }

        await _commandScheduler.EnqueueAsync(new ScanStorageServerCommand(server.Id.Value));
    }
}
