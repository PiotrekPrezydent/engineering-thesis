using Dara.BuildingBlocks.Application.Commands;
using Dara.BuildingBlocks.Application.Secrets;
using Dara.Modules.Groups.Domain.AgentOwners;

namespace Dara.Modules.Groups.Application.AgentOwners.Commands.ChangeApiKey;

internal class ChangeApiKeyCommandHandler : ICommandHandler<ChangeApiKeyCommand>
{
    private readonly IAgentOwnerRepository _owners;
    private readonly ISecretProtector _protector;

    public ChangeApiKeyCommandHandler(IAgentOwnerRepository owners, ISecretProtector protector)
    {
        _owners = owners;
        _protector = protector;
    }

    public async Task HandleAsync(ChangeApiKeyCommand command)
    {
        // an account without an agent owner has no keys, the rule of the missing key answers for it
        var userId = new UserId(command.UserId);
        var owner = await _owners.FindByIdAsync(userId) ?? AgentOwner.Create(userId);

        // a change without a new key still moves the saved one to the current key of the server
        var id = new ApiKeyId(command.ApiKeyId);
        var encryptedKey = command.Key is not null
            ? _protector.ProtectApiKey(userId, id, command.Key)
            : owner.FindApiKey(id) is { } saved ? _protector.RenewApiKey(userId, saved) : null;
        owner.ChangeApiKey(id, command.Name, encryptedKey);
    }
}
