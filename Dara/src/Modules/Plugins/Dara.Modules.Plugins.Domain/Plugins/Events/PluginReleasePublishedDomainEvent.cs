using Dara.BuildingBlocks.Domain.Events;
using Dara.Modules.Plugins.Domain.Plugins.Releases;

namespace Dara.Modules.Plugins.Domain.Plugins.Events;

// after the save the clients of the account that owns the plugin get the release as their target, others wait for a consent
public record PluginReleasePublishedDomainEvent(PluginId PluginId, PluginReleaseId ReleaseId) : DomainEventBase;
