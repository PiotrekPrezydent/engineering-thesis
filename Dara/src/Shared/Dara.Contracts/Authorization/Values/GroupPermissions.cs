namespace Dara.Contracts.Authorization.Values;

// the permissions of a group that a client program asks for
public static class GroupPermissions
{
    public const string Rename = "rename_group";
    public const string ConfigureAgent = "configure_group_agent";
    public const string RemoveMember = "remove_group_member";
    public const string RegenerateJoinCode = "regenerate_group_join_code";
    public const string Delete = "delete_group";
    public const string Leave = "leave_group";
}
