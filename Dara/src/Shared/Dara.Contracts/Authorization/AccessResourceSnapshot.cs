namespace Dara.Contracts.Authorization;

// a resource type a module declares: its relations (with the type of their subjects, Grantable when a caller with
// manage_access grants them through the api) and its permissions as sums of relations and arrows
// (e.g. "owner->identity.user:read + parent->plugins.storage_server:moderate")
public record AccessResourceSnapshot(string Type, string Module, IReadOnlyList<AccessRelationSnapshot> Relations,
    IReadOnlyList<AccessPermissionSnapshot> Permissions);

public record AccessRelationSnapshot(string Name, string SubjectType, bool Grantable);

public record AccessPermissionSnapshot(string Code, string Expression);