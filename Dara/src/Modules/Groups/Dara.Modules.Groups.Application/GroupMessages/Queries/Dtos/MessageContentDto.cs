using Dara.Modules.Groups.Domain.GroupMessages.Contents;

namespace Dara.Modules.Groups.Application.GroupMessages.Queries.Dtos;

// Kind says which of the other fields is filled; the result of a tool call never comes here
public record MessageContentDto(string Kind, string? Text, Guid? MemberId, Guid? AgentRunId, Guid? ToolCallId)
{
    internal static MessageContentDto From(MessageContent content)
    {
        return content switch
        {
            TextContent text => new MessageContentDto("Text", text.Text, null, null, null),
            MemberJoined joined => new MessageContentDto("MemberJoined", null, joined.MemberId.Value, null, null),
            MemberLeft left => new MessageContentDto("MemberLeft", null, left.MemberId.Value, null, null),
            MemberRemoved removed => new MessageContentDto("MemberRemoved", null, removed.MemberId.Value, null, null),
            PlanProposed proposed => new MessageContentDto("PlanProposed", null, null, proposed.AgentRunId.Value, null),
            ToolCallEnded ended => new MessageContentDto("ToolCallEnded", null, null, null, ended.ToolCallId.Value),
            RunEnded ended => new MessageContentDto("RunEnded", null, null, ended.AgentRunId.Value, null),
            _ => throw new ArgumentOutOfRangeException(nameof(content), content.GetType().Name, "unknown content")
        };
    }
}
