using Dara.BuildingBlocks.Application.Queries;
using Dara.Modules.Plugins.Application.FileStorageServers.Queries.Dtos;

namespace Dara.Modules.Plugins.Application.FileStorageServers.Queries.GetStorageServer;

// null when there is no such server or it was removed
public record GetStorageServerQuery(Guid ServerId) : IQuery<StorageServerDto?>;
