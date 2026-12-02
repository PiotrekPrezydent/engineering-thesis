using Dara.BuildingBlocks.Domain;

namespace Dara.Modules.Plugins.Domain.PluginInstallations;

public record PluginInstallationId(Guid Value) : BaseEntityId(Value);
