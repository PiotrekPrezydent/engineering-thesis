namespace Dara.Contracts.Groups.Values;

// each kind fills one field of MessageContentResponse
public static class MessageContentKinds
{
    // Text
    public const string Text = "Text";
    // MemberId
    public const string MemberJoined = "MemberJoined";
    // AgentRunId
    public const string PlanProposed = "PlanProposed";
    // ToolCallId
    public const string ToolCallEnded = "ToolCallEnded";
    // AgentRunId
    public const string RunEnded = "RunEnded";
}
