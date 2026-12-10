namespace Dara.Modules.Identity.Domain.Users.Rules;

public class LoginMustBeUniqueRule : IBusinessRule
{
    private readonly string _normalizedLogin;
    private readonly IUserUniquenessChecker _checker;

    public LoginMustBeUniqueRule(string normalizedLogin, IUserUniquenessChecker checker)
    {
        _normalizedLogin = normalizedLogin;
        _checker = checker;
    }

    public string Message => "Login is already taken";

    public bool IsBroken()
    {
        return _checker.IsLoginTaken(_normalizedLogin);
    }
}
