using Dara.BuildingBlocks.Application.Commands;

namespace Dara.Modules.Plugins.Application.FileStorageServers.Commands.RegisterStorageServer;

// the owner is the account of the caller; returns the id of the server
public record RegisterStorageServerCommand(Guid OwnerId, string Name, string ServerTypeName, string Url, string? AuthConfig) : ICommand<Guid>;
