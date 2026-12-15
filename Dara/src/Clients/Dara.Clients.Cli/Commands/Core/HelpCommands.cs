using Dara.Clients.Cli.Input;
using Dara.Clients.Cli.Output;

namespace Dara.Clients.Cli.Commands.Core;

// help from the registry and the end of the console
public sealed class HelpCommands(CommandRegistry registry, ConsoleOutput output, Action exit) : ICommandSet
{
    public IEnumerable<ConsoleCommand> Commands =>
    [
        new("help", "help [command]", "the commands, or the usage of one", HelpAsync) { RequiresSession = false },
        new("exit", "exit", "waits up to 10 s for running tool calls and closes the client with its plugin processes",
            Exit) { Aliases = ["quit"], RequiresSession = false }
    ];

    private Task HelpAsync(CommandArguments arguments, CancellationToken cancellationToken)
    {
        var words = new List<string>();
        while (arguments.OptionalText() is { } word)
            words.Add(word);

        if (words.Count == 0)
        {
            output.Table("no commands", ["command", "aliases", "what it does"], registry.Commands.Select(c =>
                (IReadOnlyList<string?>)[c.Usage, string.Join(", ", c.Aliases), c.Description]));
            output.Line("Ids are written whole; words with spaces go in \"...\" or '...'.");
            return Task.CompletedTask;
        }

        if (!registry.TryMatch(words, out var command, out _))
            throw new CommandUsageException($"no command {string.Join(' ', words)}");

        output.Line($"{command.Usage}");
        output.Line($"  {command.Description}");
        if (command.Aliases.Count > 0)
            output.Line($"  aliases: {string.Join(", ", command.Aliases)}");
        if (command.RequiresSession)
            output.Line("  needs a signed-in client");
        return Task.CompletedTask;
    }

    private Task Exit(CommandArguments arguments, CancellationToken cancellationToken)
    {
        arguments.End();
        exit();
        return Task.CompletedTask;
    }
}
