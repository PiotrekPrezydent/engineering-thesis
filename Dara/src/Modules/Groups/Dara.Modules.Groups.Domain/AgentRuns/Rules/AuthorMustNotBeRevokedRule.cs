using Dara.Modules.Groups.Domain.Members;

namespace Dara.Modules.Groups.Domain.AgentRuns.Rules;

// a revoked client stays in the group, but it writes nothing and starts no run
public class AuthorMustNotBeRevokedRule : IBusinessRule
{
    private readonly Member _author;

    public AuthorMustNotBeRevokedRule(Member author)
    {
        _author = author;
    }

    public string Message => "The client of the author was revoked";

    public bool IsBroken()
    {
        return _author.IsRevoked;
    }
}
