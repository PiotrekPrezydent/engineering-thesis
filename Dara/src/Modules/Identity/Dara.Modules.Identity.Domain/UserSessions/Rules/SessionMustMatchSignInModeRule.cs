namespace Dara.Modules.Identity.Domain.UserSessions.Rules;

// refresh tokens are only for a session with tokens, sign-ins of browsers only for the session of the panel
public class SessionMustMatchSignInModeRule : IBusinessRule
{
    private readonly SessionMode _mode;
    private readonly SessionMode _expected;

    public SessionMustMatchSignInModeRule(SessionMode mode, SessionMode expected)
    {
        _mode = mode;
        _expected = expected;
    }

    public string Message => $"A session in mode {_mode} takes no change of a session in mode {_expected}";

    public bool IsBroken()
    {
        return _mode != _expected;
    }
}
