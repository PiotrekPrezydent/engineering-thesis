using Dara.BuildingBlocks.Infrastructure;
using Dara.BuildingBlocks.Infrastructure.Mediation.HandlerResolving;
using Dara.BuildingBlocks.Infrastructure.Processing.Commands;
using Dara.Modules.Identity.Application;
using Dara.Modules.Identity.Application.UserSessions.Authentication;

namespace Dara.Modules.Identity.Infrastructure;

public class IdentityModule : ModuleBase, IIdentityModule
{
    private readonly PanelSignInAuthenticator _panelSignInAuthenticator;

    public IdentityModule(ICommandExecutor commandExecutor, IHandlersResolver handlersResolver, PanelSignInAuthenticator panelSignInAuthenticator) : base(commandExecutor, handlersResolver)
    {
        _panelSignInAuthenticator = panelSignInAuthenticator;
    }

    public Task<PanelSignInResult?> AuthenticatePanelSignInAsync(Guid panelSignInId)
    {
        return _panelSignInAuthenticator.AuthenticateAsync(panelSignInId);
    }
}
