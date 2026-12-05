using Dara.BuildingBlocks.Domain.Events;
using Dara.Modules.Plugins.Domain.Common;
using Dara.Modules.Plugins.Domain.PluginCollections;

namespace Dara.Modules.Plugins.Domain.Plugins.Events;

// the plugin belongs to its collection for good and the account that added it owns it (published as relations after the
// save)
public record PluginCreatedDomainEvent(PluginId PluginId, PluginCollectionId CollectionId, UserId CreatorId) : DomainEventBase;
