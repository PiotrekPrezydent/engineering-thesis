using Dara.Server.BuildingBlocks.Domain;

namespace Dara.Server.Modules.Plugins.Domain.PluginCollections;

public record PluginCollectionId(Guid Value) : BaseEntityId(Value);
