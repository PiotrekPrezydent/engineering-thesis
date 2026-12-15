namespace Dara.Clients.Sdk.Events.ToolCalls;

// a tool call was accepted and its method starts on this client
public sealed record ToolCallStarted(Guid ToolCallId, Guid? AgentRunId, string FunctionName) : DaraClientEvent;
