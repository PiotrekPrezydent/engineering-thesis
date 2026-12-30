using Dara.BuildingBlocks.Application.Commands;
using Dara.BuildingBlocks.Application.Secrets;
using Dara.Modules.Groups.Application.Ports;
using Dara.Modules.Groups.Domain.AgentOwners;

namespace Dara.Modules.Groups.Application.AgentOwners.Commands.AddApiKey;

// the first key or configuration of an account creates its agent owner
internal class AddApiKeyCommandHandler : ICommandHandler<AddApiKeyCommand, Guid>
{
    private readonly IAgentOwnerRepository _owners;
    private readonly ISecretProtector _protector;
    private readonly IModelProviders _providers;

    public AddApiKeyCommandHandler(IAgentOwnerRepository owners, ISecretProtector protector, IModelProviders providers)
    {
        _owners = owners;
        _protector = protector;
        _providers = providers;
    }

    public async Task<Guid> HandleAsync(AddApiKeyCommand command)
    {
        var userId = new UserId(command.UserId);
        var owner = await _owners.FindByIdAsync(userId);
        if (owner is null)
        {
            owner = AgentOwner.Create(userId);
            await _owners.AddAsync(owner);
        }

        var id = new ApiKeyId(Guid.NewGuid());
        var apiKey = owner.AddApiKey(id, command.Name, command.ProviderName, _protector.ProtectApiKey(userId, id, command.Key));
        _providers.EnsureKnown(apiKey.ProviderName);

        return apiKey.Id.Value;
    }
}
