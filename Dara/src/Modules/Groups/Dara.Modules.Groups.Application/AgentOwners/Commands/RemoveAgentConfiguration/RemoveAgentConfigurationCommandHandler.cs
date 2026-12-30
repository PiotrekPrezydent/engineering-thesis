using Dara.BuildingBlocks.Application.Commands;
using Dara.Modules.Groups.Domain.AgentOwners;

namespace Dara.Modules.Groups.Application.AgentOwners.Commands.RemoveAgentConfiguration;

// groups that chose the configuration lose their agent later, each by its own command
internal class RemoveAgentConfigurationCommandHandler : ICommandHandler<RemoveAgentConfigurationCommand>
{
    private readonly IAgentOwnerRepository _owners;

    public RemoveAgentConfigurationCommandHandler(IAgentOwnerRepository owners)
    {
        _owners = owners;
    }

    public async Task HandleAsync(RemoveAgentConfigurationCommand command)
    {
        // an account without an agent owner has no configurations, the rule of the missing configuration answers for it
        var userId = new UserId(command.UserId);
        var owner = await _owners.FindByIdAsync(userId) ?? AgentOwner.Create(userId);

        owner.RemoveConfiguration(new AgentConfigurationId(command.AgentConfigurationId));
    }
}
