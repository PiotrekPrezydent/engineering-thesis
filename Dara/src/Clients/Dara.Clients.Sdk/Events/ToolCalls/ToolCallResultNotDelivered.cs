namespace Dara.Clients.Sdk.Events.ToolCalls;

// the answer to a tool call did not reach the server: 404 (a call of another client), 409 tool_call_not_awaiting (a
// timeout, a cancel) or no success in all the tries
public sealed record ToolCallResultNotDelivered(Guid ToolCallId, string Reason) : DaraClientEvent;
