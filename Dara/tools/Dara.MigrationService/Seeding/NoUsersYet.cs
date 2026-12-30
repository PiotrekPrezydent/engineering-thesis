using Dara.Modules.Identity.Domain.Users;

namespace Dara.MigrationService.Seeding;

// the seed writes accounts only into an empty database of Identity (Program checks Users), so no login or email is
// taken yet; a login repeated in the seed data is stopped by the unique index
public sealed class NoUsersYet : IUserUniquenessChecker
{
    public static readonly NoUsersYet Instance = new();

    public bool IsLoginTaken(string normalizedLogin) => false;

    public bool IsEmailTaken(string normalizedEmail) => false;
}
