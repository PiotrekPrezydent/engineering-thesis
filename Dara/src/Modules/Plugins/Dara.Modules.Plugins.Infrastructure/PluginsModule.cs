using Dara.BuildingBlocks.Infrastructure;
using Dara.BuildingBlocks.Infrastructure.Mediation.HandlerResolving;
using Dara.BuildingBlocks.Infrastructure.Processing.Commands;
using Dara.Modules.Plugins.Application;

namespace Dara.Modules.Plugins.Infrastructure;

public class PluginsModule : ModuleBase, IPluginsModule
{
    public PluginsModule(ICommandExecutor commandExecutor, IHandlersResolver handlersResolver) : base(commandExecutor, handlersResolver)
    {
    }
}
