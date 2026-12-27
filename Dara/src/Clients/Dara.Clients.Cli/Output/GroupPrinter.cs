using Dara.Contracts.Groups.Responses;
using Dara.Contracts.Groups.Values;

namespace Dara.Clients.Cli.Output;

// groups: the list, one group with its members, the messages of a page with their channel and author, the agent of a
// group and a join code
public sealed class GroupPrinter(ConsoleOutput output)
{
    public void PrintGroups(IReadOnlyList<GroupSummaryResponse> groups)
    {
        output.Table("no groups", ["group", "name", "owner", "members"], groups.Select(g =>
            (IReadOnlyList<string?>)[g.GroupId.ToString(), g.Name, g.IsOwner ? "you" : g.OwnerName, g.MemberCount.ToString()]));
    }

    public void PrintGroup(GroupResponse group)
    {
        var lines = new List<string>
        {
            $"group {group.GroupId}",
            $"  name {group.Name}",
            $"  owner {(group.IsOwner ? "you" : group.OwnerName)} ({group.OwnerId})",
            $"  created {ConsoleOutput.Time(group.CreatedAt)}",
            group.AgentConfigurationId is { } configurationId
                ? $"  agent configuration {configurationId}: group agent {group.GroupId}"
                : "  no agent"
        };
        if (group.JoinCode is { } joinCode)
            lines.Add($"  join code {joinCode.JoinCode}, {Expiry(joinCode)}");

        output.Lines(lines);
        output.Table("  no members", ["member", "name", "kind", "tools", "state"], group.Members.Select(m =>
            (IReadOnlyList<string?>)[m.MemberId.ToString(), m.IsOwner ? $"{m.Name} (owner)" : m.Name, m.Kind, m.ToolCount.ToString(),
                MemberState(m)]));
    }

    public void PrintCreated(string name, CreateGroupResponse created)
    {
        output.Lines(
        [
            $"group {name} created: {created.GroupId}",
            $"  join code {created.JoinCode}, it does not expire; group join-code {created.GroupId} makes a new one"
        ]);
    }

    public void PrintJoinCode(Guid groupId, JoinCodeResponse joinCode)
    {
        output.Lines([$"join code of group {groupId}: {joinCode.JoinCode}", $"  {Expiry(joinCode)}; the old code no longer works"]);
    }

    // the newest first; the cursor reads the older page
    public void PrintMessages(Guid groupId, IReadOnlyList<GroupMessageResponse> messages, string? nextCursor)
    {
        output.Table("no messages", ["sent", "channel", "author", "message"], messages.Select(m =>
            (IReadOnlyList<string?>)[ConsoleOutput.Time(m.SentAt), m.Channel, m.Author.Name, Content(m)]));
        if (nextCursor != null)
            output.Line($"older: group messages {groupId} --cursor {nextCursor}");
    }

    public void PrintAgent(Guid groupId, GroupAgentResponse agent)
    {
        if (agent.AgentConfigurationId is not { } configurationId)
        {
            output.Line($"group {groupId} has no agent: group agent set {groupId} <configurationId> (configurations are made in the panel)");
            return;
        }

        output.Lines(
        [
            $"agent of group {groupId}",
            $"  configuration {agent.Name} ({configurationId})",
            $"  model {agent.ProviderName} {agent.ModelName}"
        ]);
    }

    private static string Content(GroupMessageResponse message)
    {
        var content = message.Content;
        var text = content.Kind switch
        {
            MessageContentKinds.Text => content.Text ?? "",
            MessageContentKinds.MemberJoined => $"member {content.MemberId} joined",
            MessageContentKinds.MemberLeft => $"member {content.MemberId} left",
            MessageContentKinds.MemberRemoved => $"member {content.MemberId} was removed",
            MessageContentKinds.PlanProposed => $"plan proposed: run show {content.AgentRunId}",
            MessageContentKinds.ToolCallEnded => $"tool call ended: call show {content.ToolCallId}",
            MessageContentKinds.RunEnded => $"agent run ended: run show {content.AgentRunId}",
            _ => content.Kind
        };
        return message.AgentRunId is { } agentRunId ? $"{text} (agent run {agentRunId})" : text;
    }

    private static string Expiry(JoinCodeResponse joinCode)
    {
        return joinCode.ExpiresAt is { } expiresAt ? $"valid until {ConsoleOutput.Time(expiresAt)}" : "does not expire";
    }

    private static string MemberState(GroupMemberResponse member)
    {
        return member.IsRevoked ? "revoked" : member.IsConnected ? "connected" : "not connected";
    }
}
