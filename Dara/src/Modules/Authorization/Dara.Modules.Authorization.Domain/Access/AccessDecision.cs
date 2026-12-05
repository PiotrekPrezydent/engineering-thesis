using Dara.BuildingBlocks.Domain;

namespace Dara.Modules.Authorization.Domain.Access;

// the answer of a check and, when allowed, the way that allowed it (the tuples from the object to the caller), for
// explaining a decision to a person; denied has no way: nothing allowed
public sealed record AccessDecision(bool Allowed, string? Via) : IValueObject
{
    public static readonly AccessDecision Denied = new(false, null);

    public static AccessDecision AllowedVia(string via) => new(true, via);
}
