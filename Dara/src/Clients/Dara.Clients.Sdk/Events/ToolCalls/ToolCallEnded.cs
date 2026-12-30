namespace Dara.Clients.Sdk.Events.ToolCalls;

// the method of a tool call ended: its result as json, or the error the server gets
public sealed record ToolCallEnded(Guid ToolCallId, string FunctionName, bool Succeeded, string? ResultJson, string? Error)
    : DaraClientEvent;
