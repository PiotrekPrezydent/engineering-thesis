using Dara.Server.BuildingBlocks.Domain;

namespace Dara.Server.Modules.Plugins.Domain.Plugins;

public record PluginVariableId(Guid Value) : BaseEntityId(Value);
