namespace Dara.Clients.Cli.Input;

// a typed command that cannot run as written: a missing, wrong or extra argument, a quote not closed; the shell shows
// the reason and the usage line of the command
public sealed class CommandUsageException(string reason) : Exception(reason);
