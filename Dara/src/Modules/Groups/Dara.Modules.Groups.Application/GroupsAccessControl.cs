using Dara.BuildingBlocks.Application.Authorization;
using Dara.Modules.Groups.Integration;

namespace Dara.Modules.Groups.Application;

// the names of Groups in the graph of relations; its policy: GroupsCompositionRoot.ConfigureAccessControl; the names
// other modules use are in GroupsAccess (Integration)
public static class GroupsAccessControl
{
    public const string ModuleName = "groups";

    public const string Group = GroupsAccess.Group;
}

public sealed class GroupResource : IAccessResource
{
    public static string ResourceType => GroupsAccessControl.Group;
}

public sealed record GroupRelation : ResourceRelation<GroupResource>
{
    // the client that created the group
    public static readonly GroupRelation Owner = new("owner");

    // every member, the creator too
    public static readonly GroupRelation Member = new("member");

    private GroupRelation(string value) : base(value) { }
}

public sealed record GroupPermission : ResourcePermission<GroupResource>
{
    public static readonly GroupPermission Read = new("read");
    public static readonly GroupPermission SendMessage = new("send_message");
    public static readonly GroupPermission ManageMembers = new("manage_members");

    // the settings of the agent of the group
    public static readonly GroupPermission Configure = new("configure");

    private GroupPermission(string action) : base(action) { }
}