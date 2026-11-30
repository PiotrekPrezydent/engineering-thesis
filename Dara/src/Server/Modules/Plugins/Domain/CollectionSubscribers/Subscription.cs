using Dara.Server.BuildingBlocks.Domain;
using Dara.Server.Modules.Plugins.Domain.PluginCollections;

namespace Dara.Server.Modules.Plugins.Domain.CollectionSubscribers;

public record Subscription(PluginCollectionId CollectionId) : IValueObject;
