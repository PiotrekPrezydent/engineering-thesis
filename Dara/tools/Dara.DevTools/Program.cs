using Dara.DevTools.Interaction;
using Dara.DevTools.Processes;

namespace Dara.DevTools;

// the developer console of Dara: starts the server and console clients in windows of their own, watches them and calls
// plugin functions; everything it started stops when it ends (q, Ctrl+C or closing its window)
class Program
{
    private static int _stopped;

    static async Task Main()
    {
        var paths = DevPaths.Find(AppContext.BaseDirectory) ?? DevPaths.Find(Environment.CurrentDirectory);
        if (paths is null)
        {
            Console.WriteLine($"{DevPaths.SolutionFile} not found above {AppContext.BaseDirectory} or {Environment.CurrentDirectory}");
            return;
        }

        var prompt = Prompt.ForConsole();
        var board = new ProcessBoard(Console.Out);
        Console.CancelKeyPress += (_, _) => StopAll(board);
        AppDomain.CurrentDomain.ProcessExit += (_, _) => StopAll(board);

        Console.WriteLine($"Dara DevTools, solution {paths.Root}");
        var commands = new DevCommands(paths, prompt, board);
        await new Menu("Dara DevTools", prompt, () => commands.Items, isMain: true).RunAsync();
        StopAll(board);
    }

    private static void StopAll(ProcessBoard board)
    {
        if (Interlocked.Exchange(ref _stopped, 1) != 0 || board.Running.Count == 0)
            return;

        Console.WriteLine("stopping everything the tool started");
        board.StopAllAsync().GetAwaiter().GetResult();
    }
}
