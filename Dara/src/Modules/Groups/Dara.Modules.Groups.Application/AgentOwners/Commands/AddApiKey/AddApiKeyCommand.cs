using Dara.BuildingBlocks.Application.Commands;

namespace Dara.Modules.Groups.Application.AgentOwners.Commands.AddApiKey;

// the plain key only until the handler encrypts it; returns the id of the new key
public record AddApiKeyCommand(Guid UserId, string Name, string ProviderName, string Key) : ICommand<Guid>;
