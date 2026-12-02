using Dara.BuildingBlocks.Domain;
using Dara.Modules.Plugins.Domain.PluginCollections;

namespace Dara.Modules.Plugins.Domain.CollectionSubscribers;

public record Subscription(PluginCollectionId CollectionId) : IValueObject;
