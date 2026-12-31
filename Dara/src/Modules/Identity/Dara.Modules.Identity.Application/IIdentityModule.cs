using Dara.BuildingBlocks.Application;
using Dara.Modules.Identity.Application.PanelSignIns.Authentication;

namespace Dara.Modules.Identity.Application;

public interface IIdentityModule : IModule
{
    // the host checks the sign-in of the panel cookie here: a valid use moves the idle lifetime on, so it is no query,
    // and it comes with every request of the panel, so it is no command with an entry in the log. The account and its
    // main client of a valid sign-in, null otherwise
    Task<PanelSignInResult?> AuthenticatePanelSignInAsync(Guid panelSignInId);
}
