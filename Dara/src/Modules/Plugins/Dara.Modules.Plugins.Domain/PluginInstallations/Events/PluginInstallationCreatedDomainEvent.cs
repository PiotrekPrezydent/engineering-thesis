using Dara.BuildingBlocks.Domain.Events;
using Dara.Modules.Plugins.Domain.Common;
using Dara.Modules.Plugins.Domain.Plugins;

namespace Dara.Modules.Plugins.Domain.PluginInstallations.Events;

// a client installs a plugin: the client owns the installation, the installation subscribes the plugin
public record PluginInstallationCreatedDomainEvent(PluginInstallationId InstallationId, ClientId ClientId, PluginId PluginId) : DomainEventBase;
