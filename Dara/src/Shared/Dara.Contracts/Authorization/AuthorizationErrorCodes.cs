namespace Dara.Contracts.Authorization;

// the "code" field of the problem details of a refused request of /authorization/* and of an endpoint marked with a
// permission; a hub method marked with a permission fails with a HubException whose message is Forbidden
public static class AuthorizationErrorCodes
{
    // 400, a broken rule also names the rule in the "rule" field
    public const string RuleBroken = "rule_broken";
    // 400, the route value with the id of the entity is not a guid
    public const string InvalidObjectId = "invalid_object_id";
    // 403: no relation gives the permission (default deny), or the caller does not manage access to the object
    public const string Forbidden = "forbidden";
    // 400, the relation is not granted through the api (only its module publishes it)
    public const string RelationNotGrantable = "relation_not_grantable";
    // 404
    public const string RelationNotFound = "relation_not_found";
    // 409
    public const string AlreadyRelated = "already_related";
}