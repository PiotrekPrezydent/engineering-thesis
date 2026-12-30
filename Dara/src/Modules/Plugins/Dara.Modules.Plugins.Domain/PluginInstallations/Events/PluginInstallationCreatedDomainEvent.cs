using Dara.BuildingBlocks.Domain.Events;
using Dara.Modules.Plugins.Domain.Common;
using Dara.Modules.Plugins.Domain.Plugins;

namespace Dara.Modules.Plugins.Domain.PluginInstallations.Events;

// the subscriber manages the installation from now on
public record PluginInstallationCreatedDomainEvent(PluginInstallationId InstallationId, ClientId SubscriberId, PluginId PluginId) : DomainEventBase;
