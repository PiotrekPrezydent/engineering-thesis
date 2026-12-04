using Dara.BuildingBlocks.Domain;

namespace Dara.Modules.Authorization.Domain.Access;

// who checks: the id of the calling client and its additional roles, read once per check
public sealed record CallerAccess(string CallerId, IReadOnlyList<HeldRole> AdditionalRoles) : IValueObject
{
    // the first additional role on one of the entities (or on every entity of the type, "*") that is accepted
    public HeldRole? FindAccepted(string entityType, IReadOnlyCollection<string> entityIds, IReadOnlyList<string> acceptedRoles)
    {
        return AdditionalRoles.FirstOrDefault(r => r.ObjectType == entityType && acceptedRoles.Contains(r.RoleCode)
            && (r.ObjectId == AllEntities || entityIds.Contains(r.ObjectId)));
    }

    // "*": an additional role on every entity of its type; the same value as EntityIds.All of the integration events
    public const string AllEntities = "*";
}

// an additional role the caller holds on one entity or on every entity of the type
public sealed record HeldRole(string RoleCode, string ObjectType, string ObjectId) : IValueObject;
