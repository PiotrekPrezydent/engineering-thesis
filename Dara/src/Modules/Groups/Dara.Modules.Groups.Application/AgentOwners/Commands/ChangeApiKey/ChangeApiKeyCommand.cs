using Dara.BuildingBlocks.Application.Commands;

namespace Dara.Modules.Groups.Application.AgentOwners.Commands.ChangeApiKey;

// null leaves the name or the key as it is
public record ChangeApiKeyCommand(Guid UserId, Guid ApiKeyId, string? Name, string? Key) : ICommand;
