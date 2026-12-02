using Dara.BuildingBlocks.Infrastructure;
using Dara.BuildingBlocks.Infrastructure.Mediation.HandlerResolving;
using Dara.BuildingBlocks.Infrastructure.Processing.Commands;
using Dara.Modules.Authorization.Application;

namespace Dara.Modules.Authorization.Infrastructure;

public class AuthorizationModule : ModuleBase, IAuthorizationModule
{
    public AuthorizationModule(ICommandExecutor commandExecutor, IHandlersResolver handlersResolver) : base(commandExecutor, handlersResolver)
    {
    }
}
