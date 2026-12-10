using Dara.BuildingBlocks.Application.Commands;
using Dara.Modules.Groups.Application.Ports;
using Dara.Modules.Groups.Domain.AgentOwners;

namespace Dara.Modules.Groups.Application.AgentOwners.Commands.AddApiKey;

// the first key or configuration of an account creates its agent owner
public class AddApiKeyCommandHandler : ICommandHandler<AddApiKeyCommand, Guid>
{
    private readonly IAgentOwnerRepository _owners;
    private readonly IApiKeyProtector _protector;

    public AddApiKeyCommandHandler(IAgentOwnerRepository owners, IApiKeyProtector protector)
    {
        _owners = owners;
        _protector = protector;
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

        var apiKey = owner.AddApiKey(command.Name, command.ProviderName, _protector.Protect(command.Key));
        return apiKey.Id.Value;
    }
}
