using Dara.Server.BuildingBlocks.Domain.Events;
using Dara.Server.Modules.Plugins.Domain.Common;
using Dara.Server.Modules.Plugins.Domain.Plugins;

namespace Dara.Server.Modules.Plugins.Domain.ClientPluginRegistries.Events;

public record PluginRemovedFromClientDomainEvent(ClientId ClientId, PluginId PluginId) : DomainEventBase;
