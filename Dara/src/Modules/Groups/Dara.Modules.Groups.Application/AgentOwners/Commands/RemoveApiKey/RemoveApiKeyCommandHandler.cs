using Dara.BuildingBlocks.Application.Commands;
using Dara.Modules.Groups.Domain.AgentOwners;

namespace Dara.Modules.Groups.Application.AgentOwners.Commands.RemoveApiKey;

// a key a configuration uses stays
internal class RemoveApiKeyCommandHandler : ICommandHandler<RemoveApiKeyCommand>
{
    private readonly IAgentOwnerRepository _owners;

    public RemoveApiKeyCommandHandler(IAgentOwnerRepository owners)
    {
        _owners = owners;
    }

    public async Task HandleAsync(RemoveApiKeyCommand command)
    {
        // an account without an agent owner has no keys, the rule of the missing key answers for it
        var userId = new UserId(command.UserId);
        var owner = await _owners.FindByIdAsync(userId) ?? AgentOwner.Create(userId);

        owner.RemoveApiKey(new ApiKeyId(command.ApiKeyId));
    }
}
