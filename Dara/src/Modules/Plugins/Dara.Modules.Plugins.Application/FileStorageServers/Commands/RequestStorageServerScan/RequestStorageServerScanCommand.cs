using Dara.BuildingBlocks.Application.Commands;

namespace Dara.Modules.Plugins.Application.FileStorageServers.Commands.RequestStorageServerScan;

// sent when someone looks at the plugins of a server, the default one without an id; queues a scan when the last one is
// old enough and never waits for it
public record RequestStorageServerScanCommand(Guid? ServerId) : ICommand;
