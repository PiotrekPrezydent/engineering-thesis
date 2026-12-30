namespace Dara.Clients.Cli.Commands.Core;

// every command of the console, registered explicitly by its set; a typed line matches the longest name of words or an
// alias of the table, never a prefix
public sealed class CommandRegistry
{
    private readonly List<ConsoleCommand> _commands = [];
    private readonly Dictionary<string, ConsoleCommand> _byName = new(StringComparer.OrdinalIgnoreCase);
    private int _longestName = 1;

    // in the order of registration, for help
    public IReadOnlyList<ConsoleCommand> Commands => _commands;

    public CommandRegistry Add(ICommandSet set)
    {
        foreach (var command in set.Commands)
        {
            foreach (var name in command.Aliases.Prepend(command.Name))
            {
                if (!_byName.TryAdd(name, command))
                    throw new InvalidOperationException($"the command {name} is registered twice");

                _longestName = Math.Max(_longestName, name.Split(' ').Length);
            }

            _commands.Add(command);
        }

        return this;
    }

    // the commands whose names begin with these words and go on, e.g. "group show" for "group"
    public IReadOnlyList<ConsoleCommand> StartingWith(IReadOnlyList<string> words)
    {
        var start = string.Join(' ', words) + " ";
        return _commands.Where(c => c.Name.StartsWith(start, StringComparison.OrdinalIgnoreCase)).ToList();
    }

    // the command and the number of words its name took
    public bool TryMatch(IReadOnlyList<string> words, out ConsoleCommand command, out int nameWords)
    {
        for (nameWords = Math.Min(_longestName, words.Count); nameWords > 0; nameWords--)
        {
            if (_byName.TryGetValue(string.Join(' ', words.Take(nameWords)), out command!))
                return true;
        }

        command = null!;
        return false;
    }
}
