using Dara.Modules.Identity.Domain.Users.Passwords;

namespace Dara.Modules.Identity.Domain.Users.Rules;

// a change of the account takes the current password again, so a stolen cookie alone cannot take the account over
public class CurrentPasswordMustMatchRule : IBusinessRule
{
    private readonly string _passwordHash;
    private readonly string? _currentPassword;
    private readonly IPasswordHasher _hasher;

    public CurrentPasswordMustMatchRule(string passwordHash, string? currentPassword, IPasswordHasher hasher)
    {
        _passwordHash = passwordHash;
        _currentPassword = currentPassword;
        _hasher = hasher;
    }

    public string Message => "Current password is wrong";

    public bool IsBroken()
    {
        return _currentPassword is null || _hasher.Verify(_passwordHash, _currentPassword) == PasswordCheck.Failed;
    }
}
