using Dara.BuildingBlocks.Application.Commands;
using Dara.Modules.Groups.Application.AgentOwners.Commands.AddAgentConfiguration;
using Dara.Modules.Groups.Domain.AgentOwners;

namespace Dara.Modules.Groups.Application.AgentOwners.Commands.ChangeAgentConfiguration;

// only future runs see the change, a run keeps the configuration it froze
public class ChangeAgentConfigurationCommandHandler : ICommandHandler<ChangeAgentConfigurationCommand>
{
    private readonly IAgentOwnerRepository _owners;

    public ChangeAgentConfigurationCommandHandler(IAgentOwnerRepository owners)
    {
        _owners = owners;
    }

    public async Task HandleAsync(ChangeAgentConfigurationCommand command)
    {
        // an account without an agent owner has no configurations, the rule of the missing configuration answers for it
        var userId = new UserId(command.UserId);
        var owner = await _owners.FindByIdAsync(userId) ?? AgentOwner.Create(userId);

        owner.ChangeConfiguration(new AgentConfigurationId(command.AgentConfigurationId), command.Name, command.ProviderName,
            command.ModelName, AddAgentConfigurationCommandHandler.ToApiKeyId(command.ApiKeyId),
            AddAgentConfigurationCommandHandler.ToEndpoint(command.Endpoint), command.SystemPrompt);
    }
}
