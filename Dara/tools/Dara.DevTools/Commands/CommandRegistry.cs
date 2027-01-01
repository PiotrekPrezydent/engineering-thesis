using Dara.DevTools.Parts;

namespace Dara.DevTools.Commands;

// the commands by name; the help is built from it and the main menu runs them
public sealed class CommandRegistry
{
    private readonly PartContext _context;

    public CommandRegistry(PartContext context)
    {
        _context = context;
        Commands =
        [
            new UpCommand(context),
            new DownCommand(context),
            new RestartCommand(context),
            new StatusCommand(context),
            new LogsCommand(context),
            new CheckCommand(context),
            new SetupCommand(context),
            new ClientCommand(context),
            new ReloadClientsCommand(context),
            new PluginsCommand(context),
            new TestCommand(context)
        ];
    }

    public IReadOnlyList<IDevCommand> Commands { get; }

    public IDevCommand? Find(string name)
    {
        return Commands.FirstOrDefault(c => c.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
    }

    // one command of the command line and its exit code
    public async Task<int> RunAsync(IReadOnlyList<string> args)
    {
        if (args.Count == 0 || args[0] is "help" or "--help" or "-h" or "/?")
        {
            _context.Prompt.Say(HelpText.Of(this));
            return DevCommand.Done;
        }

        var command = Find(args[0]);
        if (command is null)
        {
            _context.Prompt.Say($"no command {args[0]}");
            _context.Prompt.Say(HelpText.Of(this));
            return DevCommand.WrongUse;
        }

        CommandLine line;
        try
        {
            line = CommandLine.Parse(args);
        }
        catch (ArgumentException e)
        {
            _context.Prompt.Say($"{e.Message}; usage: {command.Usage}");
            return DevCommand.WrongUse;
        }

        var unknown = line.Switches.Where(s => !command.Switches.Contains(s, StringComparer.OrdinalIgnoreCase)).ToList();
        if (unknown.Count > 0)
        {
            _context.Prompt.Say($"{command.Name} does not know {string.Join(", ", unknown)}; usage: {command.Usage}");
            return DevCommand.WrongUse;
        }

        return await RunAsync(command, line);
    }

    // a known problem of a command is its message, not a stack trace
    public async Task<int> RunAsync(IDevCommand command, CommandLine line)
    {
        try
        {
            _context.Supervisor.Refresh();
            return await command.RunAsync(line);
        }
        catch (ArgumentException e)
        {
            _context.Say($"{e.Message}; usage: {command.Usage}");
            return DevCommand.WrongUse;
        }
        catch (InvalidOperationException e)
        {
            _context.Say($"x {e.Message}");
            return DevCommand.Failed;
        }
        catch (Exception e)
        {
            // the runtime would print the message without the redactor
            _context.Say($"x {command.Name} failed: {e.GetType().Name}: {e.Message}");
            return DevCommand.Failed;
        }
    }
}
