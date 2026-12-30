using Dara.Modules.Identity.Domain.Users;

namespace Dara.Modules.Identity.UnitTests.Fakes;

public class FakeUniquenessChecker : IUserUniquenessChecker
{
    public HashSet<string> Logins { get; } = new();
    public HashSet<string> Emails { get; } = new();

    public bool IsLoginTaken(string normalizedLogin) => Logins.Contains(normalizedLogin);

    public bool IsEmailTaken(string normalizedEmail) => Emails.Contains(normalizedEmail);
}
