using Dara.BuildingBlocks.Infrastructure.AccessControl;

namespace Dara.Modules.Groups.Application.AccessControl;

// the names of the module in the relation graph; GroupsCompositionRoot says which relations give the permissions
public static class GroupsAuth
{
    public static readonly ResourceType Group = new("group");
    public static readonly ResourceType AgentRun = new("agent_run");
    public static readonly ResourceType MemberToolCall = new("member_tool_call");

    // a client as a member of groups, only a subject; its id is the id of the client
    public static readonly ResourceType Member = new("member");

    public static class Relations
    {
        // the member that created the group
        public static readonly RelationName Owner = new("owner");
        // a member of the group, its owner too
        public static readonly RelationName Member = new("member");

        // the group of a run, the run of a tool call
        public static readonly RelationName Parent = new("parent");

        // the member that sent the prompt of a run
        public static readonly RelationName Author = new("author");
        // a member whose tools the run froze at its start
        public static readonly RelationName Participant = new("participant");

        // the member that runs a tool call
        public static readonly RelationName Executor = new("executor");
    }

    public static class Permissions
    {
        public static readonly PermissionName GetGroup = new("get_group");
        public static readonly PermissionName GetGroupMessages = new("get_group_messages");
        public static readonly PermissionName GetGroupAgentSettings = new("get_group_agent_settings");
        // no route uses it yet
        public static readonly PermissionName GetGroupMemberTools = new("get_group_member_tools");
        public static readonly PermissionName LeaveGroup = new("leave_group");
        public static readonly PermissionName SendGroupMessage = new("send_group_message");
        public static readonly PermissionName RemoveGroupMember = new("remove_group_member");
        public static readonly PermissionName RegenerateGroupJoinCode = new("regenerate_group_join_code");
        public static readonly PermissionName RenameGroup = new("rename_group");
        public static readonly PermissionName ConfigureGroupAgent = new("configure_group_agent");
        public static readonly PermissionName DeleteGroup = new("delete_group");

        public static readonly PermissionName GetAgentRun = new("get_agent_run");
        public static readonly PermissionName DecideAgentRunPlan = new("decide_agent_run_plan");
        public static readonly PermissionName CancelAgentRun = new("cancel_agent_run");

        public static readonly PermissionName GetMemberToolCall = new("get_member_tool_call");
    }
}
