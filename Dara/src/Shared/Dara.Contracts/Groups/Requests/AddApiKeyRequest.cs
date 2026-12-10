namespace Dara.Contracts.Groups.Requests;

// the key is never in an answer
public record AddApiKeyRequest(string Name, string ProviderName, string Key);
