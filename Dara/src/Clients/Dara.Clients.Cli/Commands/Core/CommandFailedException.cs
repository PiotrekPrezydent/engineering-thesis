namespace Dara.Clients.Cli.Commands.Core;

// a command that ran, did not do its job (a refused sign-in, a connection that failed) and already said why; the runner
// only counts it as failed
public sealed class CommandFailedException : Exception;
