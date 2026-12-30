using Dara.BuildingBlocks.Application.Commands;

namespace Dara.Modules.Groups.Application.AgentOwners.Commands.RemoveApiKey;

public record RemoveApiKeyCommand(Guid UserId, Guid ApiKeyId) : ICommand;
