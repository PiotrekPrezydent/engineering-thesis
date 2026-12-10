namespace Dara.Modules.Identity.Domain.Users.Passwords;

public enum PasswordCheck
{
    Failed,
    Success,
    // the password is right, but the hash was made with older settings and is replaced
    SuccessRehashNeeded
}
