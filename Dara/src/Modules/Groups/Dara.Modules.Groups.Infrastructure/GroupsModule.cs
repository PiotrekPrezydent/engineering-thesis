using Dara.BuildingBlocks.Infrastructure;
using Dara.BuildingBlocks.Infrastructure.Mediation.HandlerResolving;
using Dara.BuildingBlocks.Infrastructure.Processing.Commands;
using Dara.Modules.Groups.Application;

namespace Dara.Modules.Groups.Infrastructure;

public class GroupsModule : ModuleBase, IGroupsModule
{
    public GroupsModule(ICommandExecutor commandExecutor, IHandlersResolver handlersResolver) : base(commandExecutor, handlersResolver)
    {
    }
}
