using Dara.BuildingBlocks.Application.Commands;
using Dara.Modules.Groups.Domain.Groups;
using Dara.Modules.Groups.Domain.Members;

namespace Dara.Modules.Groups.Application.Groups.Commands.RegenerateJoinCode;

// the old code stops working, the new one replaces it whole
internal class RegenerateJoinCodeCommandHandler : ICommandHandler<RegenerateJoinCodeCommand, RegenerateJoinCodeResult>
{
    private readonly IGroupRepository _groups;
    private readonly TimeProvider _timeProvider;

    public RegenerateJoinCodeCommandHandler(IGroupRepository groups, TimeProvider timeProvider)
    {
        _groups = groups;
        _timeProvider = timeProvider;
    }

    public async Task<RegenerateJoinCodeResult> HandleAsync(RegenerateJoinCodeCommand command)
    {
        var group = await _groups.GetByIdAsync(new GroupId(command.GroupId));
        group.RegenerateJoinCode(new MemberId(command.EditorId), command.ExpiresAt, _timeProvider.GetUtcNow().UtcDateTime);
        return new RegenerateJoinCodeResult(group.JoinCode.Value, group.JoinCode.ExpiresAt);
    }
}
