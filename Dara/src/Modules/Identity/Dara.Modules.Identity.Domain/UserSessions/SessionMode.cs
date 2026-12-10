namespace Dara.Modules.Identity.Domain.UserSessions;

// how the client signs in: depends on whether it is the main client, not on its kind
public enum SessionMode
{
    // refresh tokens, every client registered with a code
    Tokens,
    // sign-ins of browsers with a cookie, the main client
    Panel
}
