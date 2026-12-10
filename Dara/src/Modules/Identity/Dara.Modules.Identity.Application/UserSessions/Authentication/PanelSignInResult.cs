using Dara.Modules.Identity.Domain.Users;

namespace Dara.Modules.Identity.Application.UserSessions.Authentication;

// the account and its main client (the subject of the cookie in Authorization)
public record PanelSignInResult(Guid UserId, Guid MainClientId);
