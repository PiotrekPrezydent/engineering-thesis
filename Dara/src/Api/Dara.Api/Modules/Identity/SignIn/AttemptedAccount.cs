namespace Dara.Api.Modules.Identity.SignIn;

// the account a password sign-in tries to enter, whether it exists or not; the login is null when no account can have it
public sealed record AttemptedAccount(string? Login);
