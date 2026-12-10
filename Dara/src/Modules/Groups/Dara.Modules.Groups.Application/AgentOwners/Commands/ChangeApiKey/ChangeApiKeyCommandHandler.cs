using Dara.BuildingBlocks.Application.Commands;
using Dara.Modules.Groups.Application.Ports;
using Dara.Modules.Groups.Domain.AgentOwners;

namespace Dara.Modules.Groups.Application.AgentOwners.Commands.ChangeApiKey;

public class ChangeApiKeyCommandHandler : ICommandHandler<ChangeApiKeyCommand>
{
    private readonly IAgentOwnerRepository _owners;
    private readonly IApiKeyProtector _protector;

    public ChangeApiKeyCommandHandler(IAgentOwnerRepository owners, IApiKeyProtector protector)
    {
        _owners = owners;
        _protector = protector;
    }

    public async Task HandleAsync(ChangeApiKeyCommand command)
    {
        // an account without an agent owner has no keys, the rule of the missing key answers for it
        var userId = new UserId(command.UserId);
        var owner = await _owners.FindByIdAsync(userId) ?? AgentOwner.Create(userId);

        var encryptedKey = command.Key is null ? null : _protector.Protect(command.Key);
        owner.ChangeApiKey(new ApiKeyId(command.ApiKeyId), command.Name, encryptedKey);
    }
}
