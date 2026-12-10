namespace Dara.Modules.Identity.Domain.Clients.Rules;

// the main client keeps its name, gets no login code and lives as long as the account
public class ClientMustNotBeMainRule : IBusinessRule
{
    private readonly bool _isMain;

    public ClientMustNotBeMainRule(bool isMain)
    {
        _isMain = isMain;
    }

    public string Message => "The main client of the account cannot be renamed, revoked or signed in with a code";

    public bool IsBroken()
    {
        return _isMain;
    }
}
