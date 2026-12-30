using Dara.Modules.Identity.Domain.PanelSignIns;
using Dara.Modules.Identity.Domain.Users;
using Dara.Modules.Identity.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Dara.Modules.Identity.Infrastructure.PanelSignIns;

internal class PanelSignInRepository : IPanelSignInRepository
{
    private readonly IdentityContext _context;

    public PanelSignInRepository(IdentityContext context)
    {
        _context = context;
    }

    public async Task AddAsync(PanelSignIn signIn)
    {
        await _context.PanelSignIns.AddAsync(signIn);
    }

    public void Remove(PanelSignIn signIn)
    {
        _context.PanelSignIns.Remove(signIn);
    }

    public async Task<PanelSignIn?> FindByIdAsync(PanelSignInId id)
    {
        return await _context.PanelSignIns.FirstOrDefaultAsync(s => s.Id == id);
    }

    public async Task<IReadOnlyList<PanelSignIn>> GetOfAccountAsync(UserId userId)
    {
        return await _context.PanelSignIns.Where(s => s.UserId == userId).ToListAsync();
    }
}
