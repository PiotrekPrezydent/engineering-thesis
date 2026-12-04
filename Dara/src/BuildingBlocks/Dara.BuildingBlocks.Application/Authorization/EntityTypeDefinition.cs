using Dara.BuildingBlocks.Integration.Authorization;

namespace Dara.BuildingBlocks.Application.Authorization;

// a kind of entity of the module that is a node of the graph of relations, e.g. "groups.group": the module name, a dot
// and the resource in snake case; permissions, roles and relations are declared on it (ADR-0035)
public sealed record EntityTypeDefinition(string Code)
{
    public const string ManageAccessAction = AccessCodes.ManageAccess;

    // the one type of the whole schema whose entities call the server (identity.client): a check asks whether the
    // sender, an entity of this type, holds a role on an object; only Identity declares it
    public bool IsCaller { get; init; }

    // the one permission that lets a holder grant and revoke additional roles and managed relations on an entity of
    // the type, e.g. "groups.group:manage_access"
    public string ManageAccessPermissionCode => ManageAccessPermissionCodeOf(Code);

    public static string ManageAccessPermissionCodeOf(string typeCode)
    {
        return AccessCodes.ManageAccessPermission(typeCode);
    }

    // the entity is gone for good: its tuples and additional roles disappear
    public EntityRemovedIntegrationEvent Removed(Guid id, DateTime occurredOn)
    {
        return new EntityRemovedIntegrationEvent(Guid.NewGuid(), occurredOn, Code, EntityIds.Of(id));
    }
}
