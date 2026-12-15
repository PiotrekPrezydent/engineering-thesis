namespace Dara.Clients.Sdk.Plugins.Execution.Isolated.Protocol;

// process to app: the end of one call, the result as json text or the error
internal sealed record InvokeResultMessage(Guid ToolCallId, bool Succeeded, string? ResultJson, string? Error) : PipeMessage;
