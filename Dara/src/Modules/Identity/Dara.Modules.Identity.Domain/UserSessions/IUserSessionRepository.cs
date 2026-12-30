using Dara.Modules.Identity.Domain.Clients;

namespace Dara.Modules.Identity.Domain.UserSessions;

public interface IUserSessionRepository : IRepository
{
    Task AddAsync(UserSession session);

    // one session per client, none for the main client of an account
    Task<UserSession?> FindByClientIdAsync(ClientId clientId);

    // any token of a session, used or not, so a reuse is recognized
    Task<UserSession?> FindByTokenHashAsync(string tokenHash);
}
