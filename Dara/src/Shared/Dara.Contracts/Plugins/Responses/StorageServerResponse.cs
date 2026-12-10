namespace Dara.Contracts.Plugins.Responses;

// HasAuthConfig instead of the secret
public record StorageServerResponse(
    Guid Id,
    string Name,
    string ServerTypeName,
    string Url,
    bool IsDefault,
    Guid OwnerId,
    int LivePluginCount,
    bool HasAuthConfig);
