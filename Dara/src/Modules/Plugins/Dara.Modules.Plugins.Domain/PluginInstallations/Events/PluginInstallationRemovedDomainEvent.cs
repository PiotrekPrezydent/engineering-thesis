using Dara.BuildingBlocks.Domain.Events;
using Dara.Modules.Plugins.Domain.Common;
using Dara.Modules.Plugins.Domain.Plugins;

namespace Dara.Modules.Plugins.Domain.PluginInstallations.Events;

// uninstalled, the plugin was removed or the client revoked; every relation of the installation goes
public record PluginInstallationRemovedDomainEvent(PluginInstallationId InstallationId, ClientId SubscriberId, PluginId PluginId) : DomainEventBase;
