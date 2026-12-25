using Dara.BuildingBlocks.Application.Commands;
using Dara.BuildingBlocks.Application.Outbound;
using Dara.Modules.Groups.Application.AgentOwners.Commands.AddAgentConfiguration;
using Dara.Modules.Groups.Application.Ports;
using Dara.Modules.Groups.Domain.AgentOwners;

namespace Dara.Modules.Groups.Application.AgentOwners.Commands.ChangeAgentConfiguration;

// only future runs see the change, a run keeps the configuration it froze
public class ChangeAgentConfigurationCommandHandler : ICommandHandler<ChangeAgentConfigurationCommand>
{
    private readonly IAgentOwnerRepository _owners;
    private readonly IModelProviders _providers;
    private readonly IOutboundAddressPolicy _outbound;

    public ChangeAgentConfigurationCommandHandler(IAgentOwnerRepository owners, IModelProviders providers, IOutboundAddressPolicy outbound)
    {
        _owners = owners;
        _providers = providers;
        _outbound = outbound;
    }

    public async Task HandleAsync(ChangeAgentConfigurationCommand command)
    {
        // an account without an agent owner has no configurations, the rule of the missing configuration answers for it
        var userId = new UserId(command.UserId);
        var owner = await _owners.FindByIdAsync(userId) ?? AgentOwner.Create(userId);

        var endpoint = AddAgentConfigurationCommandHandler.ToEndpoint(command.Endpoint);
        owner.ChangeConfiguration(new AgentConfigurationId(command.AgentConfigurationId), command.Name, command.ProviderName,
            command.ModelName, AddAgentConfigurationCommandHandler.ToApiKeyId(command.ApiKeyId),
            endpoint, command.SystemPrompt);
        _providers.EnsureKnown(command.ProviderName);
        if (endpoint is not null)
            _outbound.EnsureMayBeSaved(endpoint);
    }
}
