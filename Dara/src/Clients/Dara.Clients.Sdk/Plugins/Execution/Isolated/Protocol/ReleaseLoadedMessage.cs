namespace Dara.Clients.Sdk.Plugins.Execution.Isolated.Protocol;

// process to app: the problems of the methods by method key (none when all of them run), or the error of a release that
// could not be loaded at all
internal sealed record ReleaseLoadedMessage(IReadOnlyDictionary<string, string> Problems, string? Error, bool IsTransient = false) : PipeMessage;
