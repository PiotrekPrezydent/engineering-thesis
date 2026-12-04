using Dara.BuildingBlocks.Domain;

namespace Dara.Modules.Authorization.Domain.Access;

// the answer of a check and, when allowed, the way that allowed it (an additional role or an access path), for
// explaining a decision to a person; denied has no way: nothing allowed
public sealed record AccessDecision(bool Allowed, string? Via) : IValueObject
{
    public static readonly AccessDecision Denied = new(false, null);

    public static AccessDecision AllowedVia(string via) => new(true, via);
}
