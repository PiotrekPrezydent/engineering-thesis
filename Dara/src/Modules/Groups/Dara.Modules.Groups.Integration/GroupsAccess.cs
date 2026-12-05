using Dara.BuildingBlocks.Integration.Authorization;

namespace Dara.Modules.Groups.Integration;

// the names of Groups other modules may use in their access policies
public static class GroupsAccess
{
    public const string Group = "groups.group";

    // every member of the group
    public static readonly AccessPermission GroupRead = new(Group, "read");
}