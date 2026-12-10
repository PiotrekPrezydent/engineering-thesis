using Dara.BuildingBlocks.Application.Commands;

namespace Dara.Modules.Plugins.Application.FileStorageServers.Commands.RemoveStorageServer;

public record RemoveStorageServerCommand(Guid ServerId) : ICommand;
