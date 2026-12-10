using Dara.BuildingBlocks.Domain.Events;
using Dara.Modules.Plugins.Domain.Common;

namespace Dara.Modules.Plugins.Domain.PluginInstallations.Events;

// one change, one event; after the save the handler publishes the whole state of the installation
public record PluginInstallationChangedDomainEvent(PluginInstallationId InstallationId, ClientId SubscriberId) : DomainEventBase;
