using System.Globalization;
using Dara.Contracts.Http;

namespace Dara.Contracts.Groups.Routes;

// the groups of the caller, their members, messages and chosen agent
public static class GroupRoutes
{
    public const string Prefix = "/groups";

    public const string Groups = Prefix;

    public const string GroupTemplate = "/{groupId:guid}";
    public static string Group(Guid groupId) => $"{Prefix}/{groupId}";

    public const string JoinTemplate = GroupTemplate + "/join";
    public static string Join(Guid groupId) => $"{Group(groupId)}/join";

    public const string LeaveTemplate = GroupTemplate + "/leave";
    public static string Leave(Guid groupId) => $"{Group(groupId)}/leave";

    public const string MemberTemplate = GroupTemplate + "/members/{memberId:guid}";
    public static string Member(Guid groupId, Guid memberId) => $"{Group(groupId)}/members/{memberId}";

    public const string JoinCodeTemplate = GroupTemplate + "/join-code";
    public static string JoinCode(Guid groupId) => $"{Group(groupId)}/join-code";

    // GET reads one channel of MessageChannels from the newest message, POST sends a message and takes no query
    public const string MessagesTemplate = GroupTemplate + "/messages";
    public static string Messages(Guid groupId, string? channel = null, string? cursor = null, int? limit = null) =>
        QueryString.Append(
            $"{Group(groupId)}/messages",
            ("channel", channel),
            ("cursor", cursor),
            ("limit", limit?.ToString(CultureInfo.InvariantCulture)));

    public const string AgentTemplate = GroupTemplate + "/agent";
    public static string Agent(Guid groupId) => $"{Group(groupId)}/agent";
}
