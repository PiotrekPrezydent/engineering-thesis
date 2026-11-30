using Dara.Server.BuildingBlocks.Domain.Events;
using Dara.Server.Modules.Plugins.Domain.Common;

namespace Dara.Server.Modules.Plugins.Domain.PluginInstallations.Events;

// one change, one event; after the save the handler publishes the state of the installation with this version
public record PluginInstallationChangedDomainEvent(PluginInstallationId InstallationId, ClientId ClientId, int Version) : DomainEventBase;
