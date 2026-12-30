using Dara.BuildingBlocks.Application.Commands;
using Dara.Modules.Groups.Domain.Groups;
using Dara.Modules.Groups.Domain.Members;

namespace Dara.Modules.Groups.Application.Groups.Commands.DeleteGroup;

// soft delete; runs in progress are stopped later by the handler of the event
internal class DeleteGroupCommandHandler : ICommandHandler<DeleteGroupCommand>
{
    private readonly IGroupRepository _groups;
    private readonly TimeProvider _timeProvider;

    public DeleteGroupCommandHandler(IGroupRepository groups, TimeProvider timeProvider)
    {
        _groups = groups;
        _timeProvider = timeProvider;
    }

    public async Task HandleAsync(DeleteGroupCommand command)
    {
        var group = await _groups.GetByIdAsync(new GroupId(command.GroupId));
        group.Delete(new MemberId(command.EditorId), _timeProvider.GetUtcNow().UtcDateTime);
    }
}
