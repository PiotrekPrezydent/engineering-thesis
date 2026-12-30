using Dara.BuildingBlocks.Application.Commands;
using Dara.BuildingBlocks.Application.Outbound;
using Dara.Modules.Groups.Application.Ports;
using Dara.Modules.Groups.Domain.AgentOwners;

namespace Dara.Modules.Groups.Application.AgentOwners.Commands.AddAgentConfiguration;

// the first key or configuration of an account creates its agent owner; the rules of the key and the endpoint are in it,
// only the server knows its providers and only the operator which private addresses are allowed
internal class AddAgentConfigurationCommandHandler : ICommandHandler<AddAgentConfigurationCommand, Guid>
{
    private readonly IAgentOwnerRepository _owners;
    private readonly IModelProviders _providers;
    private readonly IOutboundAddressPolicy _outbound;

    public AddAgentConfigurationCommandHandler(IAgentOwnerRepository owners, IModelProviders providers, IOutboundAddressPolicy outbound)
    {
        _owners = owners;
        _providers = providers;
        _outbound = outbound;
    }

    public async Task<Guid> HandleAsync(AddAgentConfigurationCommand command)
    {
        var userId = new UserId(command.UserId);
        var owner = await _owners.FindByIdAsync(userId);
        if (owner is null)
        {
            owner = AgentOwner.Create(userId);
            await _owners.AddAsync(owner);
        }

        var configuration = owner.AddConfiguration(command.Name, command.ProviderName, command.ModelName,
            AgentConfigurationInput.ToApiKeyId(command.ApiKeyId), AgentConfigurationInput.ToEndpoint(command.Endpoint), command.SystemPrompt);
        _providers.EnsureKnown(configuration.ProviderName);
        if (configuration.Endpoint is { } endpoint)
        {
            _providers.EnsureAcceptsEndpoint(configuration.ProviderName);
            _outbound.EnsureMayBeSaved(endpoint);
        }

        return configuration.Id.Value;
    }
}
