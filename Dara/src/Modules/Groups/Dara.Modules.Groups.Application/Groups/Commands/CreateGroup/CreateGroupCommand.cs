using Dara.BuildingBlocks.Application.Commands;

namespace Dara.Modules.Groups.Application.Groups.Commands.CreateGroup;

// the owner is the client of the request; the group makes its own join code
public record CreateGroupCommand(Guid OwnerId, string Name) : ICommand<CreateGroupResult>;
