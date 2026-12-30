using Dara.BuildingBlocks.Domain.Exceptions;
using Dara.Modules.Identity.Domain.Users;
using Dara.Modules.Identity.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Dara.Modules.Identity.Infrastructure.Users;

internal class UserRepository : IUserRepository
{
    private readonly IdentityContext _context;

    public UserRepository(IdentityContext context)
    {
        _context = context;
    }

    public async Task<User> GetByIdAsync(UserId id)
    {
        return await _context.Users.SingleOrDefaultAsync(u => u.Id == id)
               ?? throw new EntityNotFoundException("User", id);
    }

    public async Task<User?> FindByClientRegistrationCodeHashAsync(string codeHash)
    {
        return await _context.Users.FirstOrDefaultAsync(u => u.ClientRegistrationCodes.Any(c => c.Hash == codeHash));
    }

    public async Task<IReadOnlyList<User>> GetWithExpiredClientRegistrationCodesAsync(DateTime now, int limit)
    {
        return await _context.Users.Where(u => u.ClientRegistrationCodes.Any(c => c.ExpiresAt <= now))
            .OrderBy(u => u.Id).Take(limit).ToListAsync();
    }

    public async Task<User?> FindByLoginAsync(string login)
    {
        var normalized = User.NormalizeLogin(login);
        return await _context.Users.FirstOrDefaultAsync(e => e.Login == normalized);
    }

    public async Task AddAsync(User user)
    {
        await _context.Users.AddAsync(user);
    }
}
