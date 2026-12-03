using Dara.BuildingBlocks.Domain;

namespace Dara.Modules.Plugins.Domain.FileStorageServers;

public record FileStorageServerId(Guid Value) : BaseEntityId(Value);
