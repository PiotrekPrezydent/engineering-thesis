namespace Dara.Contracts.Plugins.Requests;

// null leaves the field as it is
public record ChangeStorageServerRequest(string? Name, string? Url, string? AuthConfig);
