using Dara.Server.BuildingBlocks.Application.Commands;

namespace Dara.Server.Modules.Plugins.Application.Plugins.SetPluginAutoUpdatePolicy;

public record SetPluginAutoUpdatePolicyCommand(Guid PluginId, bool AllowsAutoUpdate) : ICommand;
