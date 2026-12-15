namespace Dara.Clients.Sdk.Events.ToolCalls;

// the method is unknown here or disabled: the client ran nothing and sent a rejection, not a result with an error
public sealed record ToolCallRejected(Guid ToolCallId, string FunctionName, string Reason) : DaraClientEvent;
