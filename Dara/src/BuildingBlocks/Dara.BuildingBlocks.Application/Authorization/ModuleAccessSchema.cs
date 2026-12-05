namespace Dara.BuildingBlocks.Application.Authorization;

// what one module gives the graph of relations, as its resource policies build it: its resources, their relations and
// their permissions; Authorization joins the schemas of all modules at the start of the host and checks them together
// (a subject type or an arrow may name a resource of another module); nothing of it is stored
public sealed record ModuleAccessSchema(string Module, IReadOnlyList<ResourceSchema> Resources);

// ActAsPermission: only on the caller type (identity.client): the permission a caller needs on a client to stand for
// it, so a tuple that names that client matches the caller too (the panel acts for every client of its account)
public sealed record ResourceSchema(string Type, IReadOnlyList<RelationSchema> Relations, IReadOnlyList<PermissionSchema> Permissions,
    string? ActAsPermission = null)
{
    public bool IsCaller => ActAsPermission is not null;
}

// object#name@subject: the subjects of its tuples are entities of SubjectType; Grantable: a caller with the permission
// manage_access on the object adds and removes its tuples through the api, besides the facts the module publishes
public sealed record RelationSchema(string Name, string SubjectType, bool Grantable = false);

// a permission is the sum of its terms, like in SpiceDB: read = self + owner + member + group->groups.group:read
public sealed record PermissionSchema(string Code, IReadOnlyList<PermissionTerm> Terms)
{
    public string Expression => string.Join(" + ", Terms.Select(t => t.Text));
}

// Self: the object is the caller itself (only on the caller type); a relation alone: a tuple of the object names the
// caller (a subject of the caller type); an arrow (SubjectPermission set): a subject of the relation, of any type,
// on which the caller holds SubjectPermission (a permission code of the subject type)
public sealed record PermissionTerm(string? Relation, string? SubjectPermission)
{
    public static readonly PermissionTerm Self = new(null, null);

    public static PermissionTerm Of(string relation) => new(relation, null);

    public static PermissionTerm Arrow(string relation, string subjectPermission) => new(relation, subjectPermission);

    public bool IsSelf => Relation is null;

    public bool IsArrow => SubjectPermission is not null;

    public string Text => IsSelf ? "self" : IsArrow ? $"{Relation}->{SubjectPermission}" : Relation!;
}
