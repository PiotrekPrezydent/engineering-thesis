namespace Dara.Contracts.Groups.Values;

// each kind fills one field of MessageContentResponse
public static class MessageContentKinds
{
    // Text
    public const string Text = "Text";
    // MemberId
    public const string MemberJoined = "MemberJoined";
    // MemberId
    public const string MemberLeft = "MemberLeft";
    // MemberId, the owner of the group removed it
    public const string MemberRemoved = "MemberRemoved";
    // AgentRunId
    public const string PlanProposed = "PlanProposed";
    // ToolCallId
    public const string ToolCallEnded = "ToolCallEnded";
    // AgentRunId
    public const string RunEnded = "RunEnded";
}
