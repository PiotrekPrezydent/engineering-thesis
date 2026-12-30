namespace Dara.Contracts.Plugins.Requests;

// the account of the caller becomes the owner; AuthConfig is never in an answer
public record RegisterStorageServerRequest(string Name, string ServerTypeName, string Url, string? AuthConfig);
