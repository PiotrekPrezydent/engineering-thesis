using Dara.Server.BuildingBlocks.Domain.Events;

namespace Dara.Server.Modules.Plugins.Domain.Plugins.Events;

// what the model sees changed, every installation publishes its state again after the save
public record PluginDocumentationChangedDomainEvent(PluginId PluginId) : DomainEventBase;
