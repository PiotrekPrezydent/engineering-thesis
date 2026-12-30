using Dara.Modules.Identity.Domain.Users;
using Dara.Modules.Identity.Infrastructure.Persistence;

namespace Dara.Modules.Identity.Infrastructure.Users;

// synchronous, because business rules are: a registration holds its thread for two short index seeks. The answer can be out
// of date when the row is saved, so the unique indexes on Login and NormalizedEmail decide; the host answers 409 then
internal class UserUniquenessChecker : IUserUniquenessChecker
{
    private readonly IdentityContext _context;

    public UserUniquenessChecker(IdentityContext context)
    {
        _context = context;
    }

    public bool IsLoginTaken(string normalizedLogin)
    {
        return _context.Users.Any(u => u.Login == normalizedLogin);
    }

    public bool IsEmailTaken(string normalizedEmail)
    {
        return _context.Users.Any(u => u.NormalizedEmail == normalizedEmail);
    }
}
