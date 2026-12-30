using Dara.Modules.Identity.Domain.Users;

namespace Dara.Modules.Identity.Domain.PanelSignIns;

public interface IPanelSignInRepository : IRepository
{
    Task AddAsync(PanelSignIn signIn);

    void Remove(PanelSignIn signIn);

    Task<PanelSignIn?> FindByIdAsync(PanelSignInId id);

    // also those that are over and not removed yet
    Task<IReadOnlyList<PanelSignIn>> GetOfAccountAsync(UserId userId);
}
