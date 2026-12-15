using Dara.Clients.Cli.Input;

namespace Dara.Clients.Cli.Commands.Core;

// one command of the console: the words of its name (e.g. "group send"), its usage line and description for help, and
// what it does; aliases are the short names kept from the old console (e.g. sm). Without a session a command that needs
// one does not run
public sealed record ConsoleCommand(
    string Name,
    string Usage,
    string Description,
    Func<CommandArguments, CancellationToken, Task> RunAsync)
{
    public IReadOnlyList<string> Aliases { get; init; } = [];

    public bool RequiresSession { get; init; } = true;
}
