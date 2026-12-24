using Dara.BuildingBlocks.Application.Commands;

namespace Dara.Modules.Plugins.Application.FileStorageServers.Commands.RequestStorageServerScan;

// queues a scan of the files of a server and never waits for it. With an id the owner of the server asks, soon after the last
// scan it is refused; without an id the module asks for the default server, soon after the last scan nothing happens
public record RequestStorageServerScanCommand(Guid? ServerId) : ICommand;
