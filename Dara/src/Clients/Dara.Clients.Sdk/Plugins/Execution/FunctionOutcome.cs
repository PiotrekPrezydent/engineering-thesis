namespace Dara.Clients.Sdk.Plugins.Execution;

// the end of one call: the result as json text (what the server takes as ResultJson), so it passes the pipe of the
// process of a plugin without a second serialization, or the error of the call
internal sealed record FunctionOutcome(bool Succeeded, string? ResultJson, string? Error);
