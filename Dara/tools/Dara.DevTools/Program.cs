using System.Runtime.InteropServices;
using Dara.DevTools.Commands;
using Dara.DevTools.Environment;
using Dara.DevTools.Interaction;
using Dara.DevTools.Parts;
using Dara.DevTools.Runtime;
using Dara.DevTools.Runtime.State;

namespace Dara.DevTools;

// the developer tool of Dara, composed by hand: without arguments the menu, which stops what it started when it ends
// (q, Ctrl+C or closing its window); with arguments one command (up, down, status, logs, ...), which leaves the parts it
// started running. The state of the parts lives in Dara/.data/devtools/state.json, so every call sees them
class Program
{
    private static int _stopped;

    static async Task<int> Main(string[] args)
    {
        var paths = DevPaths.Find(AppContext.BaseDirectory) ?? DevPaths.Find(System.Environment.CurrentDirectory);
        if (paths is null)
        {
            Console.WriteLine($"{DevPaths.SolutionFile} not found above {AppContext.BaseDirectory} or {System.Environment.CurrentDirectory}");
            return DevCommand.WrongUse;
        }

        var prompt = Prompt.ForConsole();
        var supervisor = new ProcessSupervisor(new RunStateStore(paths.StateFile), new PartCatalog());
        var env = EnvFileSet.Read(paths);
        var context = new PartContext(paths, env, SecretRedactor.From(env), prompt, supervisor);
        try
        {
            supervisor.Attach(context);
        }
        catch (InvalidOperationException e)
        {
            context.Say($"x {e.Message}");
            return DevCommand.Failed;
        }

        var registry = new CommandRegistry(context);
        if (args.Length > 0)
            return await registry.RunAsync(args);

        var menu = new MainMenu(registry, context);
        Console.CancelKeyPress += (_, _) => StopMenu(menu);
        AppDomain.CurrentDomain.ProcessExit += (_, _) => StopMenu(menu);
        // closing the window: windows ends the process a few seconds after this handler began
        using var closed = PosixSignalRegistration.Create(PosixSignal.SIGHUP, _ => StopMenu(menu));
        prompt.Say($"Dara DevTools, solution {paths.Root} (help: the commands of the menu work as arguments too)");
        await menu.RunAsync();
        Interlocked.Exchange(ref _stopped, 1);
        return DevCommand.Done;
    }

    private static void StopMenu(MainMenu menu)
    {
        if (Interlocked.Exchange(ref _stopped, 1) != 0)
            return;

        menu.StopAsync().GetAwaiter().GetResult();
    }
}
