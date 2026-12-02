using Dara.BuildingBlocks.Infrastructure;
using Dara.BuildingBlocks.Infrastructure.Mediation.HandlerResolving;
using Dara.BuildingBlocks.Infrastructure.Processing.Commands;
using Dara.Modules.Orchestration.Application;

namespace Dara.Modules.Orchestration.Infrastructure;

public class OrchestrationModule : ModuleBase, IOrchestrationModule
{
    public OrchestrationModule(ICommandExecutor commandExecutor, IHandlersResolver handlersResolver) : base(commandExecutor, handlersResolver)
    {
    }
}