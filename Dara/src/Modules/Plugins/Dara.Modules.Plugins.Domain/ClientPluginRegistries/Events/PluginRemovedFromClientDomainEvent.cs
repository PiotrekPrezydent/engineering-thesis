using Dara.BuildingBlocks.Domain.Events;
using Dara.Modules.Plugins.Domain.Common;
using Dara.Modules.Plugins.Domain.Plugins;

namespace Dara.Modules.Plugins.Domain.ClientPluginRegistries.Events;

public record PluginRemovedFromClientDomainEvent(ClientId ClientId, PluginId PluginId) : DomainEventBase;
