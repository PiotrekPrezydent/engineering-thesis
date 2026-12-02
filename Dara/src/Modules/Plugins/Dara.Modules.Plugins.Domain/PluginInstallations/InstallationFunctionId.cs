using Dara.BuildingBlocks.Domain;

namespace Dara.Modules.Plugins.Domain.PluginInstallations;

// stable for a function name between releases, tools in orchestration hang on it
public record InstallationFunctionId(Guid Value) : BaseEntityId(Value);
