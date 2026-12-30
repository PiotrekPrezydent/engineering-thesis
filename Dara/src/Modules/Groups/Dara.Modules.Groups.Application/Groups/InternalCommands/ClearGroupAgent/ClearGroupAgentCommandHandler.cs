using Dara.BuildingBlocks.Application.Commands;
using Dara.BuildingBlocks.Domain.Exceptions;
using Dara.Modules.Groups.Domain.AgentOwners;
using Dara.Modules.Groups.Domain.Groups;

namespace Dara.Modules.Groups.Application.Groups.InternalCommands.ClearGroupAgent;

// a group that chose another configuration since then stays as it is
internal class ClearGroupAgentCommandHandler : ICommandHandler<ClearGroupAgentCommand>
{
    private readonly IGroupRepository _groups;

    public ClearGroupAgentCommandHandler(IGroupRepository groups)
    {
        _groups = groups;
    }

    public async Task HandleAsync(ClearGroupAgentCommand command)
    {
        Group group;
        try
        {
            group = await _groups.GetByIdAsync(new GroupId(command.GroupId));
        }
        catch (EntityNotFoundException)
        {
            // a deleted group has no agent to clear, a retry would not find it either
            return;
        }

        group.ClearAgent(new AgentConfigurationId(command.AgentConfigurationId));
    }
}
