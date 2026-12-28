using Dara.BuildingBlocks.Application.Queries;
using Dara.Modules.Plugins.Application.FileStorageServers.Queries.Dtos;

namespace Dara.Modules.Plugins.Application.FileStorageServers.Queries.GetStorageServerScan;

// null when there is no such server or it was removed
public record GetStorageServerScanQuery(Guid ServerId) : IQuery<StorageServerScanDto?>;
