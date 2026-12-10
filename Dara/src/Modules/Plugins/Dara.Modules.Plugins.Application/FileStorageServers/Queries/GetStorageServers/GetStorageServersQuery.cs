using Dara.BuildingBlocks.Application.Queries;
using Dara.Modules.Plugins.Application.FileStorageServers.Queries.Dtos;

namespace Dara.Modules.Plugins.Application.FileStorageServers.Queries.GetStorageServers;

// the host gives the ids of the servers the caller may see; the default server is always there, every account adds plugins
// to it
public record GetStorageServersQuery(IReadOnlyCollection<Guid> Ids) : IQuery<List<StorageServerDto>>;
