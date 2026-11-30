using Dara.Server.BuildingBlocks.Domain;

namespace Dara.Server.Modules.Plugins.Domain.Plugins;

public record PluginReleaseId(Guid Value) : BaseEntityId(Value);
