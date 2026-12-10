using Dara.Modules.Identity.Domain.Clients;
using Dara.Modules.Identity.Domain.UserSessions.PanelSignIns;

namespace Dara.Modules.Identity.Domain.UserSessions;

public interface IUserSessionRepository : IRepository
{
    Task AddAsync(UserSession session);

    // one session per client
    Task<UserSession?> FindByClientIdAsync(ClientId clientId);

    // any token of a session, used or not, so a reuse is recognized
    Task<UserSession?> FindByTokenHashAsync(string tokenHash);

    // the session of the panel with this sign-in of a browser
    Task<UserSession?> FindByPanelSignInIdAsync(PanelSignInId signInId);
}
