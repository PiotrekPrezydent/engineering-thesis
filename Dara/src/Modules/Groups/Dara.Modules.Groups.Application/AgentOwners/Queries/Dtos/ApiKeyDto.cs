namespace Dara.Modules.Groups.Application.AgentOwners.Queries.Dtos;

// the key itself never leaves the server, not even to its owner
public record ApiKeyDto(Guid ApiKeyId, string Name, string ProviderName);
