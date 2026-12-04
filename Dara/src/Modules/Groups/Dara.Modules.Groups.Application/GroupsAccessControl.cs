using Dara.BuildingBlocks.Application.Authorization;

namespace Dara.Modules.Groups.Application;

// the names of Groups in the graph of relations (ADR-0035, points 12 and 17-19); its policy:
// GroupsCompositionRoot.ConfigureAccessControl
public static class GroupsAccessControl
{
    public const string ModuleName = "groups";

    public const string Group = $"{ModuleName}.group";

    // the members are clients of Identity (the member id is the client id): whoever acts as the client acts as the member
    public const string IdentityClient = "identity.client";
    public const string ClientActor = "actor";
}

public sealed class GroupResource : IAccessResource
{
    public static string ResourceType => GroupsAccessControl.Group;
}

public sealed record GroupRelation : ResourceRelation<GroupResource>
{
    // the creator of the group
    public static readonly GroupRelation Owner = new("owner");

    // every member, the creator too
    public static readonly GroupRelation Member = new("member");

    // reads the group: every member; no tuples of its own, runs of the agent of the group pass it on
    public static readonly GroupRelation Reader = new("reader");

    private GroupRelation(string value) : base(value) { }
}

public sealed record GroupPermission : ResourcePermission<GroupResource>
{
    public static readonly GroupPermission Read = new("read");
    public static readonly GroupPermission SendMessage = new("send_message");
    public static readonly GroupPermission ManageMembers = new("manage_members");

    // the settings of the agent of the group (Orchestration uses this permission of the owner of the type)
    public static readonly GroupPermission Configure = new("configure");
    public static readonly GroupPermission ManageAccess = new(AccessCodes.ManageAccess);

    private GroupPermission(string action) : base(action) { }
}
