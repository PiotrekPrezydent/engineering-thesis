using Dara.BuildingBlocks.Domain.Events;

namespace Dara.Modules.Plugins.Domain.Plugins.Events;

// what the model sees of the current release changed: the installations of the author follow it, the others wait for a consent
public record PluginDocumentationChangedDomainEvent(PluginId PluginId) : DomainEventBase;
