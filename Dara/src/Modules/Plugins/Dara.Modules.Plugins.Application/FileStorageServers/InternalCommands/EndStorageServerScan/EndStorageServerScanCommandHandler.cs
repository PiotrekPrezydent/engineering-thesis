using Dara.BuildingBlocks.Application.Commands;
using Dara.Modules.Plugins.Domain.FileStorageServers;
using Dara.Modules.Plugins.Domain.StorageServerScans;

namespace Dara.Modules.Plugins.Application.FileStorageServers.InternalCommands.EndStorageServerScan;

internal class EndStorageServerScanCommandHandler : ICommandHandler<EndStorageServerScanCommand>
{
    private readonly IStorageServerScanRepository _scans;
    private readonly TimeProvider _timeProvider;

    public EndStorageServerScanCommandHandler(IStorageServerScanRepository scans, TimeProvider timeProvider)
    {
        _scans = scans;
        _timeProvider = timeProvider;
    }

    public async Task HandleAsync(EndStorageServerScanCommand command)
    {
        var scan = await _scans.FindAsync(new FileStorageServerId(command.ServerId));
        if (scan is { IsRunning: true })
        {
            scan.End(_timeProvider.GetUtcNow().UtcDateTime);
        }
    }
}
