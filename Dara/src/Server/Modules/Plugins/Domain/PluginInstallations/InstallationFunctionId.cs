using Dara.Server.BuildingBlocks.Domain;

namespace Dara.Server.Modules.Plugins.Domain.PluginInstallations;

// stable for a function name between releases, tools in orchestration hang on it
public record InstallationFunctionId(Guid Value) : BaseEntityId(Value);
