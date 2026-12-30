namespace Dara.Clients.Sdk.Plugins.Execution.Isolated.Protocol;

// app to process: cancels the token of one call; the call still answers
internal sealed record CancelMessage(Guid ToolCallId) : PipeMessage;
