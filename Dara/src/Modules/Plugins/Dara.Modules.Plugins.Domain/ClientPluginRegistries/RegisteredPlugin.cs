using Dara.BuildingBlocks.Domain;
using Dara.Modules.Plugins.Domain.PluginCollections;
using Dara.Modules.Plugins.Domain.Plugins;

namespace Dara.Modules.Plugins.Domain.ClientPluginRegistries;

public record RegisteredPlugin(PluginId PluginId, PluginCollectionId CollectionId) : IValueObject;
