namespace Dara.BuildingBlocks.Application.Authorization;

// a named set of permissions of one entity type, e.g. "groups.group#owner", the relation of a resource that gives permissions; a caller holds a role on an entity because a
// relation gives it (ADR-0035), because the entity is the caller itself (HeldBySelf) or as an additional role granted
// through the api or the seed; a role may allow no permission of its own and only carry access along the relations
// (e.g. the parent of a plugin passes the roles of its collection);
// Subordinates: roles of the same type this role stands above (an owner above a member): a holder of this role holds
// them too, so their permissions are this role's permissions (recursively);
// ManageableRoleCodes: the roles of the same type a holder of this role may grant and revoke as additional roles on the
// same entity (with the permission <type>:manage_access);
// HeldBySelf: every entity of the type holds this role on itself (a client on itself)
public sealed record RoleDefinition(string Code, EntityTypeDefinition EntityType, IReadOnlyCollection<PermissionDefinition> Permissions)
{
    public IReadOnlyCollection<RoleDefinition> Subordinates { get; init; } = [];

    public IReadOnlyCollection<string> ManageableRoleCodes { get; init; } = [];

    public bool HeldBySelf { get; init; }

    // its own permissions and those of its subordinates, recursively; a cycle (an invalid definition) ends the walk
    public IReadOnlyList<PermissionDefinition> AllPermissions()
    {
        var permissions = new List<PermissionDefinition>();
        var visited = new HashSet<string>(StringComparer.Ordinal);
        var pending = new Stack<RoleDefinition>([this]);
        while (pending.Count > 0)
        {
            var role = pending.Pop();
            if (!visited.Add(role.Code))
                continue;

            permissions.AddRange(role.Permissions);
            foreach (var subordinate in role.Subordinates)
                pending.Push(subordinate);
        }

        return permissions.Distinct().ToList();
    }
}
