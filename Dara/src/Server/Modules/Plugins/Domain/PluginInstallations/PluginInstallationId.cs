using Dara.Server.BuildingBlocks.Domain;

namespace Dara.Server.Modules.Plugins.Domain.PluginInstallations;

public record PluginInstallationId(Guid Value) : BaseEntityId(Value);
