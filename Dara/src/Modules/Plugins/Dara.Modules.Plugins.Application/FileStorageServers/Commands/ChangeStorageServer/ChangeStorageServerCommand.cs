using Dara.BuildingBlocks.Application.Commands;

namespace Dara.Modules.Plugins.Application.FileStorageServers.Commands.ChangeStorageServer;

// null leaves the field as it is
public record ChangeStorageServerCommand(Guid ServerId, string? Name, string? Url, string? AuthConfig) : ICommand;
