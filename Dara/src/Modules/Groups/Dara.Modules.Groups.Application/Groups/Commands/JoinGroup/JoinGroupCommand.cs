using Dara.BuildingBlocks.Application.Commands;

namespace Dara.Modules.Groups.Application.Groups.Commands.JoinGroup;

// the member is the client of the request
public record JoinGroupCommand(Guid GroupId, Guid MemberId, string JoinCode) : ICommand;
