using Dara.BuildingBlocks.Domain;

namespace Dara.Modules.Plugins.Domain.Plugins;

public record PluginReleaseId(Guid Value) : BaseEntityId(Value);
