using Dara.BuildingBlocks.Application.Commands;
using Dara.Modules.Groups.Domain.AgentOwners;
using Dara.Modules.Groups.Domain.Groups;
using Dara.Modules.Groups.Domain.Members;

namespace Dara.Modules.Groups.Application.Groups.Commands.ChooseGroupAgent;

// the choice decides whose key and tokens the group uses, so only a configuration of the account behind the owner fits
internal class ChooseGroupAgentCommandHandler : ICommandHandler<ChooseGroupAgentCommand>
{
    private readonly IGroupRepository _groups;
    private readonly IMemberRepository _members;
    private readonly IAgentOwnerRepository _owners;

    public ChooseGroupAgentCommandHandler(IGroupRepository groups, IMemberRepository members, IAgentOwnerRepository owners)
    {
        _groups = groups;
        _members = members;
        _owners = owners;
    }

    public async Task HandleAsync(ChooseGroupAgentCommand command)
    {
        var group = await _groups.GetByIdAsync(new GroupId(command.GroupId));

        AgentConfigurationId? configurationId = null;
        AgentOwner? groupOwner = null;
        if (command.AgentConfigurationId is { } id)
        {
            configurationId = new AgentConfigurationId(id);
            var owner = await _members.GetByIdAsync(group.OwnerId);
            groupOwner = owner.UserId is { } userId ? await _owners.FindByIdAsync(userId) : null;
        }

        group.ChooseAgent(new MemberId(command.EditorId), groupOwner, configurationId);
    }
}
