using Dara.Modules.Identity.Application.Results;
using Dara.Modules.Identity.Domain.UserSessions.PanelSignIns;
using Dara.Modules.Identity.Domain.Users;

namespace Dara.Modules.Identity.Application.UserSessions.Commands.SignInAccount;

// the account, its main client (the subject of the cookie in Authorization) and the sign-in of this browser
public record AccountSignInResult(AuthError? Error, Guid UserId, Guid MainClientId, Guid PanelSignInId)
{
    public bool Succeeded => Error == null;

    public static AccountSignInResult Failed(AuthError error) => new(error, Guid.Empty, Guid.Empty, Guid.Empty);

    public static AccountSignInResult SignedIn(Guid userId, Guid mainClientId, Guid panelSignInId) => new(null, userId, mainClientId, panelSignInId);
}
