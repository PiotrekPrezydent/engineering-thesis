using Dara.Server.BuildingBlocks.Domain.Events;

namespace Dara.Server.Modules.Plugins.Domain.Plugins.Events;

// installations with auto update move to the release after the save
public record PluginReleasePublishedDomainEvent(PluginId PluginId, PluginReleaseId ReleaseId) : DomainEventBase;
