namespace Dara.Modules.Plugins.Application.FileStorageServers.Dtos;

// HasAuthConfig instead of the secret, it never leaves the module
public record StorageServerDto(
    Guid Id,
    string Name,
    string ServerTypeName,
    string Url,
    bool IsDefault,
    Guid OwnerId,
    int LivePluginCount,
    bool HasAuthConfig);
