using Dara.BuildingBlocks.Application.Commands;

namespace Dara.Modules.Groups.Application.Groups.Commands.RemoveMember;

public record RemoveMemberCommand(Guid GroupId, Guid EditorId, Guid MemberId) : ICommand;
