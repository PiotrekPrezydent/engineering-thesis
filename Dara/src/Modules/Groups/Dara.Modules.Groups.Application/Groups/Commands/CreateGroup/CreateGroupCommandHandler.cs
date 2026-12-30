using Dara.BuildingBlocks.Application.Commands;
using Dara.Modules.Groups.Application.Members;
using Dara.Modules.Groups.Domain.Groups;
using Dara.Modules.Groups.Domain.Members;

namespace Dara.Modules.Groups.Application.Groups.Commands.CreateGroup;

// the owner must already be a member, like a client that joins
internal class CreateGroupCommandHandler : ICommandHandler<CreateGroupCommand, CreateGroupResult>
{
    private readonly IGroupRepository _groups;
    private readonly IMemberRepository _members;
    private readonly TimeProvider _timeProvider;

    public CreateGroupCommandHandler(IGroupRepository groups, IMemberRepository members, TimeProvider timeProvider)
    {
        _groups = groups;
        _members = members;
        _timeProvider = timeProvider;
    }

    public async Task<CreateGroupResult> HandleAsync(CreateGroupCommand command)
    {
        var owner = await _members.GetRegisteredAsync(new MemberId(command.OwnerId));

        var group = Group.Create(owner.Id, command.Name, _timeProvider.GetUtcNow().UtcDateTime);
        await _groups.AddAsync(group);
        return new CreateGroupResult(group.Id.Value, group.JoinCode.Value);
    }
}
