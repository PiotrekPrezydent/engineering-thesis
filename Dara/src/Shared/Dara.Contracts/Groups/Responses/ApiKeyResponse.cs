namespace Dara.Contracts.Groups.Responses;

// the key itself never leaves the server
public record ApiKeyResponse(Guid ApiKeyId, string Name, string ProviderName);
