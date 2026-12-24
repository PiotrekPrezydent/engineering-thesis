using Dara.BuildingBlocks.Application.Commands;

namespace Dara.Modules.Plugins.Application.FileStorageServers.Commands.RequestStorageServerScan;

// queues a scan of the files of a server, the default one without an id, when the last one is old enough; never waits for it
public record RequestStorageServerScanCommand(Guid? ServerId) : ICommand;
