namespace Dara.Clients.Sdk.Plugins.Execution.Isolated.Protocol;

// app to process: one call of a loaded method with the arguments of the model as json text
internal sealed record InvokeMessage(Guid ToolCallId, string MethodKey, string ArgumentsJson) : PipeMessage;
