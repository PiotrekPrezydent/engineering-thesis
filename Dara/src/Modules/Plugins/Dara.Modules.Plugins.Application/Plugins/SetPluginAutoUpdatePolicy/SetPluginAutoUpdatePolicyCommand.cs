using Dara.BuildingBlocks.Application.Commands;

namespace Dara.Modules.Plugins.Application.Plugins.SetPluginAutoUpdatePolicy;

public record SetPluginAutoUpdatePolicyCommand(Guid PluginId, bool AllowsAutoUpdate) : ICommand;
