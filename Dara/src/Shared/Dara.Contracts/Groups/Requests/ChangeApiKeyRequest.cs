namespace Dara.Contracts.Groups.Requests;

// null leaves the field as it is
public record ChangeApiKeyRequest(string? Name, string? Key);
