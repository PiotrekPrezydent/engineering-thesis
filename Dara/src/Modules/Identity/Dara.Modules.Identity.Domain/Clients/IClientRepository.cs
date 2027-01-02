using Dara.Modules.Identity.Domain.Clients.Kinds;
using Dara.Modules.Identity.Domain.Users;

namespace Dara.Modules.Identity.Domain.Clients;

public interface IClientRepository : IRepository
{
    Task AddAsync(Client client);

    Task<Client?> FindByIdAsync(ClientId id);

    // the client whose open login code has this hash
    Task<Client?> FindByLoginCodeHashAsync(string codeHash);

    // the clients of the account with an open or expired login code
    Task<IReadOnlyList<Client>> GetWithLoginCodeAsync(UserId userId);

    // at most limit clients whose login code expired
    Task<IReadOnlyList<Client>> GetWithExpiredLoginCodeAsync(DateTime now, int limit);

    // every account has exactly one, created with it
    Task<Client> GetMainAsync(UserId userId);

    // every client of the account with this type, revoked ones too (the numbering of default names)
    Task<int> CountClientsAsync(UserId userId, ClientDeviceType deviceType);
}
