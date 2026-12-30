using Dara.Modules.Identity.Domain.Users.Passwords;

namespace Dara.Modules.Identity.UnitTests.Fakes;

// a readable stand-in for the slow hash; "old:" marks a hash made with older settings
public class FakePasswordHasher(string prefix = "hash:") : IPasswordHasher
{
    public string Hash(string password) => prefix + password;

    public PasswordCheck Verify(string passwordHash, string password)
    {
        if (passwordHash == "hash:" + password)
            return PasswordCheck.Success;

        return passwordHash == "old:" + password ? PasswordCheck.SuccessRehashNeeded : PasswordCheck.Failed;
    }
}
