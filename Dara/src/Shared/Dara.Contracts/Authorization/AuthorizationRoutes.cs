namespace Dara.Contracts.Authorization;

// http endpoints of Authorization for anyone with a session (a client token or the panel cookie): the roles the
// modules declare, the additional roles of the caller, granting and revoking an additional role on one entity,
// granting and revoking a relation managed through the api (Admin, Authorized, Viewer of a resource) and checking a
// permission of the caller (Check?permission=&objectId=)
public static class AuthorizationRoutes
{
    public const string Group = "/authorization";
    public const string Roles = Group + "/roles";
    public const string MyAssignments = Group + "/me/assignments";
    public const string Assignments = Group + "/assignments";
    public const string Revoke = Assignments + "/revoke";
    public const string Check = Group + "/check";
    public const string Relations = Group + "/relations";
    public const string RevokeRelation = Relations + "/revoke";
}
