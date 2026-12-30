namespace Dara.Contracts.Groups.Routes;

// tool calls: the client that runs a call reads it from its inbox and answers with a result or a rejection, once
public static class ToolCallRoutes
{
    public const string Prefix = "/tool-calls";

    // the calls that wait for the caller
    public const string AssignedTemplate = "/assigned";
    public const string Assigned = Prefix + AssignedTemplate;

    public const string ToolCallTemplate = "/{toolCallId:guid}";
    public static string ToolCall(Guid toolCallId) => $"{Prefix}/{toolCallId}";

    public const string ResultTemplate = ToolCallTemplate + "/result";
    public static string Result(Guid toolCallId) => $"{ToolCall(toolCallId)}/result";

    public const string RejectTemplate = ToolCallTemplate + "/reject";
    public static string Reject(Guid toolCallId) => $"{ToolCall(toolCallId)}/reject";
}
