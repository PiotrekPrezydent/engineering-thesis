using Dara.Modules.Identity.Domain.Users;
using Dara.Modules.Identity.Domain.Users.Rules;

namespace Dara.Modules.Identity.Application.UserSessions.Authentication;

// the login a person typed at the panel sign-in, in the one form the account keeps. The module looks the account up by it
// and the host counts the attempts by it, so another spelling of a login gives no more guesses
public static class AccountLogin
{
    // null when no account can have this login; the database compares texts loosely (width, ignored characters), so such
    // a text could still find an account there
    public static string? Normalize(string? login)
    {
        var normalized = User.NormalizeLogin(login);
        return new LoginMustHaveValidFormatRule(normalized).IsBroken() ? null : normalized;
    }
}
