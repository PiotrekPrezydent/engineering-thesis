namespace Dara.DevTools.Commands;

// one command of the tool: the command line and the menu run the same object. The exit code: 0 done, 1 failed, 2 a
// wrong use
public interface IDevCommand
{
    string Name { get; }
    string Usage { get; }
    string Summary { get; }
    IReadOnlyCollection<string> Switches { get; }

    Task<int> RunAsync(CommandLine line);
}
