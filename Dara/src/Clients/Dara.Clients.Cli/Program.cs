using System.Text;
using Dara.Clients.Cli.Commands.Authorization;
using Dara.Clients.Cli.Commands.Core;
using Dara.Clients.Cli.Commands.Groups;
using Dara.Clients.Cli.Commands.Identity;
using Dara.Clients.Cli.Commands.Plugins;
using Dara.Clients.Cli.Commands.Session;
using Dara.Clients.Cli.Input;
using Dara.Clients.Cli.Output;
using Dara.Clients.Cli.Shell;
using Dara.Clients.Cli.Startup;
using Dara.Clients.Sdk;
using Dara.Clients.Sdk.Configuration;
using Dara.Clients.Sdk.Plugins.Execution.Isolated;
using Dara.Contracts.Identity.Values;
using Microsoft.Extensions.Logging;

namespace Dara.Clients.Cli;

// the console of one device and the host of its plugins; the same executable is also the process of one plugin
// installation in the isolated console mode. LaunchOptions describes the arguments
public static class Program
{
    public static async Task<int> Main(string[] args)
    {
        UseUnicode();

        if (DaraPluginProcess.TryRun(args) is { } exitCode)
            return exitCode;

        if (LaunchOptions.AsksForHelp(args))
        {
            Console.WriteLine(LaunchOptions.HelpText);
            return ExitCodes.Done;
        }

        if (!LaunchOptions.TryParse(args, Console.In, out var launch, out var error))
        {
            Console.Error.WriteLine(error);
            return ExitCodes.WrongArguments;
        }

        // the logs go to stderr, so they stay apart from the output of the commands
        using var loggers = LoggerFactory.Create(logging => logging
            .SetMinimumLevel(launch.LogLevel)
            .AddSimpleConsole(console =>
            {
                console.SingleLine = true;
                console.TimestampFormat = "HH:mm:ss ";
            })
            .AddConsole(console => console.LogToStandardErrorThreshold = LogLevel.Trace));

        var options = DaraClientOptions.ForInstance(launch.Instance, launch.ServerUrl) with
        {
            Kind = ClientKinds.PluginHost,
            AppType = "Pc",
            Name = launch.Name,
            PluginExecution = launch.PluginExecution,
            AllowInsecureHttp = launch.AllowHttp
        };
        await using var client = new DaraClient(options, loggers);

        using var stop = new CancellationTokenSource();
        var output = new ConsoleOutput();
        var problems = new ProblemPrinter(output);
        var acting = new ActingContext(client);
        var prompt = new ConsolePrompt(output);
        var identity = new IdentityPrinter(output);
        var groups = new GroupPrinter(output);
        var runs = new AgentRunPrinter(output);
        var plugins = new PluginPrinter(output);
        var registry = new CommandRegistry();
        registry
            .Add(new SessionCommands(client, acting, output, problems))
            .Add(new AccountCommands(acting, prompt, identity, output))
            .Add(new ClientCommands(acting, prompt, identity, output))
            .Add(new UserCommands(acting, identity))
            .Add(new AuthorizationCommands(acting, new AuthorizationPrinter(output), output))
            .Add(new GroupCommands(acting, prompt, groups, output))
            .Add(new MessageCommands(acting, groups, output))
            .Add(new GroupAgentCommands(acting, groups, output))
            .Add(new AgentRunCommands(acting, runs, output))
            .Add(new ToolCallCommands(acting, runs))
            .Add(new StorageServerCommands(acting, prompt, plugins, output))
            .Add(new PluginCommands(acting, prompt, plugins, output))
            .Add(new InstallationCommands(acting, plugins, output))
            .Add(new LocalPluginCommands(client, plugins))
            .Add(new HelpCommands(registry, output, stop.Cancel));

        var shell = new ConsoleShell(client, launch, new StartupSignIn(client, output, problems), registry,
            new CommandRunner(client, output, problems), acting, new EventPrinter(output),
            new ExecutionPlanWatcher(client, runs, output), output);
        return await shell.RunAsync(stop);
    }

    // a Windows console starts in the code page of the system, which has no letters of many languages
    private static void UseUnicode()
    {
        if (!OperatingSystem.IsWindows())
            return;

        Console.OutputEncoding = Encoding.UTF8;
        // typed letters come whole only as utf-16, a pipe or a file is utf-8
        Console.InputEncoding = Console.IsInputRedirected ? Encoding.UTF8 : Encoding.Unicode;
    }
}
