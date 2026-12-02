using Dara.BuildingBlocks.Domain;

namespace Dara.Modules.Plugins.Domain.Plugins;

public record PluginVariableId(Guid Value) : BaseEntityId(Value);
