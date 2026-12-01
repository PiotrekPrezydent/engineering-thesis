using Dara.Server.BuildingBlocks.Application.Commands;

namespace Dara.Server.Modules.Orchestration.Application.Groups.EditEndpoint;

// the address of a local model server as the owner typed it, empty removes it
public record EditEndpointCommand(Guid GroupId, Guid RequesterId, string? Endpoint) : ICommand;
