using Dara.BuildingBlocks.Integration.Authorization;

namespace Dara.BuildingBlocks.Application.Authorization;

// the names of the graph of relations: a resource type is "{module}.{resource}" in lower case snake case
// (plugins.plugin_collection), an object "{resourceType}:{id}", a relation lower case snake case (main_panel) and a
// permission "{resourceType}:{action}"; every module keeps its own names in one file <Module>AccessControl.cs of its
// Application assembly, the names other modules may use in <Module>Access.cs of its Integration assembly, and declares
// its policy in its composition root (ConfigureAccessControl)
public static class AccessCodes
{
    // the permission that lets a holder grant and revoke the relations of an object marked Grantable
    public const string ManageAccess = "manage_access";

    public static string ResourceType(string module, string resource) => $"{module}.{resource}";

    public static string Object(string resourceType, string id) => $"{resourceType}:{id}";

    public static string Permission(string resourceType, string action) => $"{resourceType}:{action}";

    public static string ManageAccessPermission(string resourceType) => Permission(resourceType, ManageAccess);

    // the resource type of a permission code: the part before the colon
    public static string ResourceTypeOf(string permissionCode) =>
        permissionCode.IndexOf(':') is var colon and > 0 ? permissionCode[..colon] : "";
}

// a kind of entity of a module in the graph, e.g. GroupResource with ResourceType "groups.group"
public interface IAccessResource
{
    static abstract string ResourceType { get; }
}

// a relation of a resource, e.g. GroupRelation.Owner with Value "owner"; bound to its resource, so a policy of another
// resource does not take it
public interface IResourceRelation<TResource> where TResource : IAccessResource
{
    string Value { get; }
}

// a permission of a resource, e.g. GroupPermission.Read with Value "groups.group:read"
public interface IResourcePermission<TResource> : IAccessPermission where TResource : IAccessResource;

// the base of the relations of one resource in <Module>AccessControl.cs:
// public sealed record GroupRelation : ResourceRelation<GroupResource>
// {
//     public static readonly GroupRelation Owner = new("owner");
//     private GroupRelation(string value) : base(value) { }
// }
public abstract record ResourceRelation<TResource>(string Value) : IResourceRelation<TResource> where TResource : IAccessResource
{
    public override string ToString() => Value;
}

// the base of the permissions of one resource: the action, e.g. "read", gives Value "{resourceType}:read"
public abstract record ResourcePermission<TResource> : IResourcePermission<TResource> where TResource : IAccessResource
{
    protected ResourcePermission(string action)
    {
        Value = AccessCodes.Permission(TResource.ResourceType, action);
    }

    public string Value { get; }

    public override string ToString() => Value;
}
