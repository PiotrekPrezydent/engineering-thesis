namespace Dara.Contracts.Authorization;

// http endpoints of Authorization for anyone with a session (a client token or the panel cookie): the schema the
// modules declare, the relations of the caller, granting and revoking a grantable relation and checking a permission
// of the caller (Check?permission=&objectId=)
public static class AuthorizationRoutes
{
    public const string Group = "/authorization";
    public const string Schema = Group + "/schema";
    public const string MyRelations = Group + "/me/relations";
    public const string Relations = Group + "/relations";
    public const string RevokeRelation = Relations + "/revoke";
    public const string Check = Group + "/check";
}