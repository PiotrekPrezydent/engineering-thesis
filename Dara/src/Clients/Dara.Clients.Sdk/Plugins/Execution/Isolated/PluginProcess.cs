using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO.Pipes;
using System.Reflection;
using System.Text;
using Dara.Clients.Sdk.Plugins.Execution.Isolated.Protocol;
using Microsoft.Extensions.Logging;

namespace Dara.Clients.Sdk.Plugins.Execution.Isolated;

// one process of a plugin: the executable of the app started again with --dara-plugin-process <pipe> <parent> and
// connected by a named pipe that only the user of the app can open. Its output goes to a log or, on Windows, to a console
// window of its own; on Windows it goes into the job object of the client at once. A stop asks it to end, gives it 5 s and
// then kills it; the programs it opened for the user stay open
internal sealed class PluginProcess
{
    private static readonly TimeSpan ConnectTimeout = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan StopTimeout = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan OutputTimeout = TimeSpan.FromSeconds(1);

    private readonly Process _process;
    private readonly NamedPipeServerStream _pipe;
    private readonly PipeFraming _framing;
    private readonly Lock _lock = new();
    private Task<int>? _stopping;

    private PluginProcess(Process process, NamedPipeServerStream pipe)
    {
        _process = process;
        _pipe = pipe;
        _framing = new PipeFraming(pipe);
    }

    // the executable of the app, under dotnet with the .dll of the app
    public static IReadOnlyList<string> DefaultCommand()
    {
        var path = Environment.ProcessPath ?? throw new InvalidOperationException("the path of the app is unknown, set PluginProcessCommand");
        if (!Path.GetFileNameWithoutExtension(path).Equals("dotnet", StringComparison.OrdinalIgnoreCase))
            return [path];

        var entry = Assembly.GetEntryAssembly()?.Location;
        return string.IsNullOrEmpty(entry)
            ? throw new InvalidOperationException("the app runs under dotnet without a .dll of its own, set PluginProcessCommand")
            : [path, entry];
    }

    // command is the executable and its first arguments; without a console the process gets a window; an IOException or a
    // TimeoutException, both no fault of the plugin, when the process does not start or does not connect within 10 s (it is
    // killed then)
    public static async Task<PluginProcess> StartAsync(IReadOnlyList<string> command, string workFolder, ConsoleLog? console,
        KillOnCloseJob? job, ILogger logger, CancellationToken cancellationToken)
    {
        var pipeName = $"dara-plugin-{Guid.NewGuid():N}";
        var pipe = new NamedPipeServerStream(pipeName, PipeDirection.InOut, 1, PipeTransmissionMode.Byte,
            PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
        Process? process = null;
        try
        {
            var start = new ProcessStartInfo(command[0]) { WorkingDirectory = workFolder };
            foreach (var argument in command.Skip(1))
                start.ArgumentList.Add(argument);
            start.ArgumentList.Add(DaraPluginProcess.Argument);
            start.ArgumentList.Add(pipeName);
            start.ArgumentList.Add(Environment.ProcessId.ToString(CultureInfo.InvariantCulture));

            if (console is null)
            {
                // the shell gives a console app a new console window
                start.UseShellExecute = true;
            }
            else
            {
                start.UseShellExecute = false;
                start.CreateNoWindow = true;
                start.RedirectStandardInput = true;
                start.RedirectStandardOutput = true;
                start.RedirectStandardError = true;
                start.StandardOutputEncoding = Encoding.UTF8;
                start.StandardErrorEncoding = Encoding.UTF8;
            }

            process = Start(start);
            if (job != null && !job.TryAdd(process))
                logger.LogWarning("The plugin process {ProcessId} is not in the job object, it may outlive the app", process.Id);

            if (console != null)
                Mirror(process, console);

            using var connect = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            connect.CancelAfter(ConnectTimeout);
            try
            {
                await pipe.WaitForConnectionAsync(connect.Token);
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                throw new TimeoutException($"the plugin process did not connect within {ConnectTimeout.TotalSeconds:0} s");
            }

            logger.LogDebug("The plugin process {ProcessId} connected", process.Id);
            return new PluginProcess(process, pipe);
        }
        catch
        {
            if (process != null)
            {
                Kill(process);
                process.Dispose();
            }

            await pipe.DisposeAsync();
            throw;
        }
    }

    public Task SendAsync(PipeMessage message, CancellationToken cancellationToken)
    {
        return _framing.WriteAsync(message, cancellationToken);
    }

    // null when the pipe ended
    public Task<PipeMessage?> ReadAsync(CancellationToken cancellationToken)
    {
        return _framing.ReadAsync(cancellationToken);
    }

    // the exit code; every call waits for the same stop
    public Task<int> StopAsync()
    {
        lock (_lock)
            return _stopping ??= StopCoreAsync();
    }

    private async Task<int> StopCoreAsync()
    {
        try
        {
            await _framing.WriteAsync(new ShutdownMessage(), CancellationToken.None).WaitAsync(StopTimeout);
        }
        catch (Exception e) when (e is IOException or ObjectDisposedException or InvalidOperationException or TimeoutException)
        {
            // the process ended already or does not read any more
        }

        while (!await EndsWithinAsync(StopTimeout))
            Kill(_process);

        try
        {
            // the last lines of its output
            await _process.WaitForExitAsync().WaitAsync(OutputTimeout);
        }
        catch (TimeoutException)
        {
            // a program the plugin opened holds the output for as long as it runs
        }

        var exitCode = _process.ExitCode;
        await _pipe.DisposeAsync();
        _process.Dispose();

        return exitCode;
    }

    // the end of the process alone, WaitForExitAsync would also wait for the end of its output
    private Task<bool> EndsWithinAsync(TimeSpan timeout)
    {
        return Task.Run(() => _process.WaitForExit(timeout));
    }

    private static Process Start(ProcessStartInfo start)
    {
        try
        {
            return Process.Start(start) ?? throw new IOException("the plugin process did not start");
        }
        catch (Win32Exception e)
        {
            throw new IOException($"the plugin process did not start: {e.Message}", e);
        }
    }

    private static void Mirror(Process process, ConsoleLog console)
    {
        process.OutputDataReceived += (_, e) => console.Write(e.Data);
        process.ErrorDataReceived += (_, e) => console.Write(e.Data);
        process.BeginOutputReadLine();
        process.BeginErrorReadLine();
        process.StandardInput.Close();
    }

    private static void Kill(Process process)
    {
        try
        {
            process.Kill();
        }
        catch (Exception e) when (e is InvalidOperationException or Win32Exception)
        {
            // it ended already
        }
    }
}
