using Dara.BuildingBlocks.Domain;

namespace Dara.Modules.Plugins.Domain.PluginCollections;

public record PluginCollectionId(Guid Value) : BaseEntityId(Value);
