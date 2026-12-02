using Dara.BuildingBlocks.Domain;

namespace Dara.Modules.Plugins.Domain.Plugins;

public record PluginId(Guid Value) : BaseEntityId(Value); 