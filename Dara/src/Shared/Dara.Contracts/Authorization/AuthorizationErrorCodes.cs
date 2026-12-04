namespace Dara.Contracts.Authorization;

// the "code" field of the problem details of a refused request of /authorization/* and of an endpoint marked with a
// permission; a hub method marked with a permission fails with a HubException whose message is Forbidden
public static class AuthorizationErrorCodes
{
    // 400, a broken rule also names the rule in the "rule" field
    public const string RuleBroken = "rule_broken";
    // 400, the route value with the id of the entity is not a guid
    public const string InvalidObjectId = "invalid_object_id";
    // 400, a role on every entity of a type (ObjectId "*") is granted and revoked only by the seed
    public const string GlobalAssignment = "global_assignment";
    // 403: no relation and no additional role gives it (default deny), or the caller does not manage access there or
    // holds no role that manages the role
    public const string Forbidden = "forbidden";
    // 404
    public const string RoleNotFound = "role_not_found";
    // 404
    public const string AssignmentNotFound = "assignment_not_found";
    // 409
    public const string AlreadyAssigned = "already_assigned";
    // 400, the relation is no relation managed through the api (only its module publishes it)
    public const string RelationNotManaged = "relation_not_managed";
    // 404
    public const string RelationNotFound = "relation_not_found";
    // 409
    public const string AlreadyRelated = "already_related";
}
