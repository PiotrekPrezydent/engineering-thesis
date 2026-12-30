using Dara.BuildingBlocks.Application.Commands;

namespace Dara.Modules.Groups.Application.Groups.Commands.LeaveGroup;

public record LeaveGroupCommand(Guid GroupId, Guid MemberId) : ICommand;
