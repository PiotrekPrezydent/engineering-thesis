using Dara.BuildingBlocks.Domain.Events;
using Dara.Modules.Plugins.Domain.FileStorageServers;

namespace Dara.Modules.Plugins.Domain.Plugins.Events;

// every client loses the plugin after the save
public record PluginRemovedDomainEvent(PluginId PluginId, FileStorageServerId ServerId) : DomainEventBase;
