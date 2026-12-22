using Dara.Clients.Cli.Commands.Core;
using Dara.Clients.Cli.Input;
using Dara.Clients.Cli.Output;
using Dara.Clients.Cli.Startup;
using Dara.Clients.Sdk;
using Dara.Clients.Sdk.Configuration;
using Dara.Clients.Sdk.Events;
using Dara.Clients.Sdk.Events.Session;
using Dara.Clients.Sdk.State;

namespace Dara.Clients.Cli.Shell;

// the console of one client instance: the events of the client are printed as they come, a typed line goes through the
// registry to the runner. exit, the end of the input and Ctrl+C wait up to 10 s for the running tool calls; Program then
// disposes the client, so no plugin process stays behind. With redirected input a script reads the exit code: a command or
// a sign-in that failed gives 1, the commands after it still run; a person at the keyboard saw the error and gets 0
public sealed class ConsoleShell(
    DaraClient client,
    LaunchOptions launch,
    StartupSignIn signIn,
    CommandRegistry registry,
    CommandRunner runner,
    ActingContext acting,
    EventPrinter events,
    ExecutionPlanWatcher planWatcher,
    ConsoleOutput output)
{
    private static readonly TimeSpan ToolCallsGrace = TimeSpan.FromSeconds(10);

    private bool _failed;

    // stop is cancelled by exit or by the first Ctrl+C; a second Ctrl+C ends the process at once. Returns one of ExitCodes
    public async Task<int> RunAsync(CancellationTokenSource stop)
    {
        ConsoleCancelEventHandler onCancel = (_, e) =>
        {
            if (stop.IsCancellationRequested)
                return;

            e.Cancel = true;
            stop.Cancel();
        };
        Console.CancelKeyPress += onCancel;
        client.EventRaised += OnEvent;
        try
        {
            var mode = launch.PluginExecution == PluginExecutionMode.IsolatedConsole
                ? "every plugin in its own console"
                : "plugins in this console";
            output.Line($"Dara client {launch.Instance}: data in {client.Options.DataFolder}, server {client.Options.ServerUrl}, {mode}");
            try
            {
                _failed = !await signIn.RunAsync(launch, stop.Token);
                await ReadCommandsAsync(stop.Token);
            }
            catch (OperationCanceledException) when (stop.IsCancellationRequested)
            {
                // Ctrl+C during the sign-in at start
            }
            catch (InstanceInUseException e)
            {
                output.Error($"{e.Message}: --instance <name>");
                return ExitCodes.InstanceInUse;
            }

            await WaitForToolCallsAsync();
            return _failed && Console.IsInputRedirected ? ExitCodes.Failed : ExitCodes.Done;
        }
        finally
        {
            client.EventRaised -= OnEvent;
            Console.CancelKeyPress -= onCancel;
        }
    }

    private async Task ReadCommandsAsync(CancellationToken stop)
    {
        while (!stop.IsCancellationRequested)
        {
            output.ShowPrompt(acting.ClientId is { } other ? $"dara as {other}> " : "dara> ");
            string? line;
            try
            {
                line = await ReadLineAsync(stop);
            }
            catch (OperationCanceledException)
            {
                output.EndPrompt(notEchoed: "");
                return;
            }

            // Windows PowerShell 5.1 puts a BOM before the input it pipes to a process
            line = line?.TrimStart('﻿');
            output.EndPrompt(Console.IsInputRedirected ? line ?? "" : null);
            if (line is null)
                return;

            if (!string.IsNullOrWhiteSpace(line) && !await ExecuteAsync(line, stop))
                _failed = true;
        }
    }

    // false when the line did not do what it says
    private async Task<bool> ExecuteAsync(string line, CancellationToken stop)
    {
        IReadOnlyList<string> words;
        try
        {
            words = CommandLineTokenizer.Split(line);
        }
        catch (CommandUsageException e)
        {
            output.Error(e.Message);
            return false;
        }

        if (!registry.TryMatch(words, out var command, out var nameWords))
        {
            output.Error($"Command {words[0]} not found: help lists the commands");
            return false;
        }

        return await runner.RunAsync(command, new CommandArguments(words.Skip(nameWords).ToList()), stop);
    }

    private async Task WaitForToolCallsAsync()
    {
        output.Line("closing the client");
        using var grace = new CancellationTokenSource(ToolCallsGrace);
        try
        {
            await client.WhenToolCallsDoneAsync(grace.Token);
        }
        catch (OperationCanceledException)
        {
            output.Error("tool calls still run after 10 s: they are stopped");
        }
    }

    private void OnEvent(DaraClientEvent clientEvent)
    {
        if (clientEvent is SessionEnded)
            acting.Clear();

        events.Print(clientEvent);
        planWatcher.Handle(clientEvent);
    }

    // Console.ReadLine blocks its thread, so it waits on another one and Ctrl+C or exit can end the console; a read that
    // is still waiting then is left behind with the process
    private static Task<string?> ReadLineAsync(CancellationToken stop)
    {
        return Task.Run(Console.ReadLine, CancellationToken.None).WaitAsync(stop);
    }
}
