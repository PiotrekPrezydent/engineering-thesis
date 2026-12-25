namespace Dara.Modules.Groups.Domain.Groups.Rules;

// a code with a past date would never work and would still replace the old one
public class JoinCodeMustExpireInFutureRule : IBusinessRule
{
    private readonly JoinCode _joinCode;
    private readonly DateTime _now;

    public JoinCodeMustExpireInFutureRule(JoinCode joinCode, DateTime now)
    {
        _joinCode = joinCode;
        _now = now;
    }

    public string Message => "The join code must expire in the future";

    public bool IsBroken()
    {
        return _joinCode.ExpiresAt <= _now;
    }
}
