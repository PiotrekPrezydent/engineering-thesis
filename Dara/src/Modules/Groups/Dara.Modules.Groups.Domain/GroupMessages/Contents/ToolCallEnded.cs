using Dara.Modules.Groups.Domain.MemberToolCalls;

namespace Dara.Modules.Groups.Domain.GroupMessages.Contents;

// well or badly, the status and the result are in the call
public sealed record ToolCallEnded(MemberToolCallId ToolCallId) : MessageContent;
