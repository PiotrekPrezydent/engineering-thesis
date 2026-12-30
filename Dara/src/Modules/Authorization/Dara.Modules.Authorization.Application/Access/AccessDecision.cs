namespace Dara.Modules.Authorization.Application.Access;

// the answer of a check and, when allowed, the way that allowed it (the tuples from the object to the caller), for the
// logs; denied has no way: nothing allowed
public sealed record AccessDecision(bool Allowed, string? Via)
{
    public static readonly AccessDecision Denied = new(false, null);

    public static AccessDecision AllowedVia(string via) => new(true, via);
}
