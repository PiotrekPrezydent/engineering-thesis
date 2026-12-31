using Dara.Modules.Identity.Domain.Clients;
using Dara.Modules.Identity.Domain.Clients.Kinds;
using Dara.Modules.Identity.Domain.Users;
using Dara.Modules.Identity.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Dara.Modules.Identity.Infrastructure.Clients;

internal class ClientRepository : IClientRepository
{
    private readonly IdentityContext _context;

    public ClientRepository(IdentityContext context)
    {
        _context = context;
    }

    public async Task AddAsync(Client client)
    {
        await _context.Clients.AddAsync(client);
    }

    public async Task<Client?> FindByIdAsync(ClientId id)
    {
        return await _context.Clients.FirstOrDefaultAsync(c => c.Id == id);
    }

    public async Task<Client?> FindByLoginCodeHashAsync(string codeHash)
    {
        return await _context.Clients.FirstOrDefaultAsync(c => c.LoginCode != null && c.LoginCode.Hash == codeHash);
    }

    public async Task<IReadOnlyList<Client>> GetWithLoginCodeAsync(UserId userId)
    {
        return await _context.Clients.Where(c => c.UserId == userId && c.LoginCode != null).ToListAsync();
    }

    public async Task<IReadOnlyList<Client>> GetWithExpiredLoginCodeAsync(DateTime now, int limit)
    {
        return await _context.Clients.Where(c => c.LoginCode != null && c.LoginCode.ExpiresAt <= now)
            .OrderBy(c => c.Id).Take(limit).ToListAsync();
    }

    public async Task<Client> GetMainAsync(UserId userId)
    {
        return await _context.Clients.FirstAsync(c => c.UserId == userId && c.IsMain);
    }

    public async Task<int> CountClientsAsync(UserId userId, ClientDeviceType deviceType)
    {
        return await _context.Clients.CountAsync(c => c.UserId == userId && c.DeviceType == deviceType);
    }
}
