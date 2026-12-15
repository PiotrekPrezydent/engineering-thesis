namespace Dara.Clients.Sdk.Plugins.Execution;

// one call of a method of an installation; the arguments of the model are the json text of the assigned tool call
internal sealed record FunctionInvocation(
    Guid ToolCallId,
    Guid InstallationId,
    string MethodKey,
    string TypeFullName,
    string MethodName,
    string ArgumentsJson);
