namespace Dara.Contracts.Errors;

// the "code" of a refused request about relations and permissions
public static class AuthorizationErrorCodes
{
    // 400, the schema has no such relation between these types
    public const string RelationNotDeclared = "relation_not_declared";
    // 400, only its module establishes the relation, the api does not grant it
    public const string RelationNotGrantable = "relation_not_grantable";
    // 400, the schema has no such permission
    public const string PermissionNotDeclared = "permission_not_declared";
    // 404, there is no such relation to revoke
    public const string RelationNotFound = "relation_not_found";
}
