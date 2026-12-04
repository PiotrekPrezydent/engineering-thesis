using Dara.BuildingBlocks.Domain.Events;
using Dara.Modules.Plugins.Domain.Common;
using Dara.Modules.Plugins.Domain.Plugins;

namespace Dara.Modules.Plugins.Domain.PluginInstallations.Events;

// the installation is gone (uninstalled, or the plugin left the client): it leaves the graph of relations
public record PluginInstallationRemovedDomainEvent(PluginInstallationId InstallationId, ClientId ClientId, PluginId PluginId) : DomainEventBase;
