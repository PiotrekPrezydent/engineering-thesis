using Dara.BuildingBlocks.Application.Commands;

namespace Dara.Modules.Groups.Application.Groups.LeaveGroup;

public record LeaveGroupCommand(Guid GroupId, Guid MemberId) : ICommand;
