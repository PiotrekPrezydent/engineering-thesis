namespace Dara.Clients.Sdk.Events.ToolCalls;

// the client stopped or its session ended while the method ran: nobody waits for its result here, and the next session of
// this client reports the call as interrupted
public sealed record ToolCallInterrupted(Guid ToolCallId, string FunctionName) : DaraClientEvent;
