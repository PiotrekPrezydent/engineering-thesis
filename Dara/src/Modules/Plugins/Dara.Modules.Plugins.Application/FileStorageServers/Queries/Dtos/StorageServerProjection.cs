using Dara.Modules.Plugins.Domain.FileStorageServers;
using Dara.Modules.Plugins.Domain.Plugins;

namespace Dara.Modules.Plugins.Application.FileStorageServers.Queries.Dtos;

internal static class StorageServerProjection
{
    // one query with the number of plugins; the encrypted access data stays in the database
    public static IQueryable<StorageServerDto> ToDtos(this IQueryable<FileStorageServer> servers, IQueryable<Plugin> plugins)
    {
        return servers.Select(s => new StorageServerDto(
            s.Id.Value,
            s.Name,
            s.ServerTypeName,
            s.Url,
            s.IsDefault,
            s.OwnerId.Value,
            plugins.Count(p => p.ServerId == s.Id && !p.IsRemoved),
            s.EncryptedAuthConfig != null));
    }
}
