using Dara.Server.BuildingBlocks.Domain;
using Dara.Server.Modules.Plugins.Domain.PluginCollections;
using Dara.Server.Modules.Plugins.Domain.Plugins;

namespace Dara.Server.Modules.Plugins.Domain.ClientPluginRegistries;

public record RegisteredPlugin(PluginId PluginId, PluginCollectionId CollectionId) : IValueObject;
