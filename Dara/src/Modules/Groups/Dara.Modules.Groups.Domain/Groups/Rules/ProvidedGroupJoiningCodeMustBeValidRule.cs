namespace Dara.Modules.Groups.Domain.Groups.Rules;

// a wrong, a replaced and an expired code look the same
public class ProvidedGroupJoiningCodeMustBeValidRule : IBusinessRule
{
    private readonly JoinCode _joinCode;
    private readonly string _providedCode;
    private readonly DateTime _now;

    public ProvidedGroupJoiningCodeMustBeValidRule(JoinCode joinCode, string providedCode, DateTime now)
    {
        _joinCode = joinCode;
        _providedCode = providedCode;
        _now = now;
    }

    public string Message => "The join code is not valid";

    public bool IsBroken()
    {
        return !_joinCode.Matches(_providedCode, _now);
    }
}
