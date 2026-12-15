using System.Globalization;

namespace Dara.Clients.Sdk.Plugins.Execution.Isolated;

// the entry of the process of a plugin in the mode IsolatedConsole. The SDK starts that process from the executable of the
// app itself, so the first line of Main of every app on the SDK is
//     if (DaraPluginProcess.TryRun(args) is { } exitCode) return exitCode;
// and the app needs no other project
public static class DaraPluginProcess
{
    internal const string Argument = "--dara-plugin-process";

    // the exit code of the plugin process when args start one (--dara-plugin-process <pipe> <parent process id>), null for
    // a normal start of the app
    public static int? TryRun(string[] args)
    {
        var at = Array.IndexOf(args, Argument);
        if (at < 0)
            return null;

        if (at + 2 >= args.Length || !int.TryParse(args[at + 2], NumberStyles.None, CultureInfo.InvariantCulture, out var parentId))
        {
            Console.Error.WriteLine($"usage: {Argument} <pipe> <parent process id>");
            return 2;
        }

        return PluginWorker.RunAsync(args[at + 1], parentId).GetAwaiter().GetResult();
    }
}
