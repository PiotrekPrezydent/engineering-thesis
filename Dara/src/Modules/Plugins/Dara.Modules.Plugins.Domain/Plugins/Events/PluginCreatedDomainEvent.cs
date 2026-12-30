using Dara.BuildingBlocks.Domain.Events;
using Dara.Modules.Plugins.Domain.Common;
using Dara.Modules.Plugins.Domain.FileStorageServers;

namespace Dara.Modules.Plugins.Domain.Plugins.Events;

// the account owns the plugin and the server is its parent, both for good
public record PluginCreatedDomainEvent(PluginId PluginId, FileStorageServerId ServerId, UserId OwnerId) : DomainEventBase;
