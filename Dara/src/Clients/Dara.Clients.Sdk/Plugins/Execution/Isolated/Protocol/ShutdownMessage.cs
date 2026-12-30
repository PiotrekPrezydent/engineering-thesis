namespace Dara.Clients.Sdk.Plugins.Execution.Isolated.Protocol;

// app to process: the end of its work (a sign-out, a removed installation, a new release, the end of the app); the calls
// that run are cancelled and the process ends
internal sealed record ShutdownMessage : PipeMessage;
