using Dara.Contracts.Http;

namespace Dara.Contracts.Authorization.Routes;

// the schema of access, the relations of the caller and of its resources, the check of a permission of the caller
public static class AuthorizationRoutes
{
    public const string Prefix = "/authorization";

    public const string SchemaTemplate = "/schema";
    public const string Schema = Prefix + SchemaTemplate;

    public const string MyRelationsTemplate = "/me/relations";
    public const string MyRelations = Prefix + MyRelationsTemplate;

    public const string RelationsTemplate = "/relations";
    public const string Relations = Prefix + RelationsTemplate;

    public static string RelationsOf(string resourceType, Guid resourceId) =>
        QueryString.Append(Relations, ("resourceType", resourceType), ("resourceId", resourceId.ToString()));

    // a relation has no id, so the whole key is in the query of DELETE; subjectRelation only for everybody in a relation
    // with the subject (group#member)
    public static string RevokeRelation(string resourceType, Guid resourceId, string relation, string subjectType, Guid subjectId,
        string? subjectRelation = null) =>
        QueryString.Append(
            Relations,
            ("resourceType", resourceType),
            ("resourceId", resourceId.ToString()),
            ("relation", relation),
            ("subjectType", subjectType),
            ("subjectId", subjectId.ToString()),
            ("subjectRelation", subjectRelation));

    public const string CheckTemplate = "/check";

    // may the caller do this, e.g. get_group on one group; the permission is named together with its resource type
    public static string Check(string resourceType, string permission, Guid resourceId) =>
        QueryString.Append(Prefix + CheckTemplate, ("resourceType", resourceType), ("permission", permission),
            ("resourceId", resourceId.ToString()));
}
