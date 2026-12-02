using Dara.BuildingBlocks.Application.Commands;

namespace Dara.Modules.Groups.Application.Groups.JoinToGroup;

public record JoinToGroupCommand(Guid GroupId, Guid MemberId, string JoinCode) : ICommand;