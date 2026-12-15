using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO.Pipes;
using System.Reflection;
using Dara.Clients.Sdk.Plugins.Execution.Isolated.Protocol;
using Microsoft.Extensions.Logging;

namespace Dara.Clients.Sdk.Plugins.Execution.Isolated;

// one console process of a plugin: the executable of the app started again with --dara-plugin-process <pipe> <parent>
// and connected by a named pipe that only the user of the app can open. On Windows it gets a console window of its own and
// goes into the job object of the client at once; elsewhere it runs without a window and its output goes to console.log
// of its work folder. A stop asks it to end, gives it 5 s and then kills its tree
internal sealed class PluginProcess
{
    private static readonly TimeSpan ConnectTimeout = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan StopTimeout = TimeSpan.FromSeconds(5);

    private readonly Process _process;
    private readonly NamedPipeServerStream _pipe;
    private readonly PipeFraming _framing;
    private readonly StreamWriter? _console;
    private readonly Lock _lock = new();
    private Task<int>? _stopping;

    private PluginProcess(Process process, NamedPipeServerStream pipe, StreamWriter? console)
    {
        _process = process;
        _pipe = pipe;
        _framing = new PipeFraming(pipe);
        _console = console;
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

    // command is the executable and its first arguments; throws when the process does not start or does not connect
    // within 10 s (it is killed then)
    public static async Task<PluginProcess> StartAsync(IReadOnlyList<string> command, string workFolder, KillOnCloseJob? job, ILogger logger,
        CancellationToken cancellationToken)
    {
        var pipeName = $"dara-plugin-{Guid.NewGuid():N}";
        var pipe = new NamedPipeServerStream(pipeName, PipeDirection.InOut, 1, PipeTransmissionMode.Byte,
            PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
        Process? process = null;
        StreamWriter? console = null;
        try
        {
            var start = new ProcessStartInfo(command[0]) { WorkingDirectory = workFolder };
            foreach (var argument in command.Skip(1))
                start.ArgumentList.Add(argument);
            start.ArgumentList.Add(DaraPluginProcess.Argument);
            start.ArgumentList.Add(pipeName);
            start.ArgumentList.Add(Environment.ProcessId.ToString(CultureInfo.InvariantCulture));

            if (OperatingSystem.IsWindows())
            {
                // the shell gives a console app a new console window
                start.UseShellExecute = true;
            }
            else
            {
                start.UseShellExecute = false;
                start.RedirectStandardInput = true;
                start.RedirectStandardOutput = true;
                start.RedirectStandardError = true;
                console = new StreamWriter(Path.Combine(workFolder, "console.log"), append: true) { AutoFlush = true };
            }

            process = Process.Start(start) ?? throw new InvalidOperationException("the plugin process did not start");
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
            return new PluginProcess(process, pipe, console);
        }
        catch
        {
            if (process != null)
            {
                Kill(process);
                process.Dispose();
            }

            await pipe.DisposeAsync();
            console?.Dispose();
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

        try
        {
            await _process.WaitForExitAsync().WaitAsync(StopTimeout);
        }
        catch (TimeoutException)
        {
            Kill(_process);
            await _process.WaitForExitAsync();
        }

        var exitCode = _process.ExitCode;
        await _pipe.DisposeAsync();
        _process.Dispose();
        if (_console != null)
        {
            lock (_console)
                _console.Dispose();
        }

        return exitCode;
    }

    private static void Mirror(Process process, StreamWriter console)
    {
        process.OutputDataReceived += (_, e) => Write(console, e.Data);
        process.ErrorDataReceived += (_, e) => Write(console, e.Data);
        process.BeginOutputReadLine();
        process.BeginErrorReadLine();
        process.StandardInput.Close();
    }

    private static void Write(StreamWriter console, string? line)
    {
        if (line is null)
            return;

        lock (console)
        {
            try
            {
                console.WriteLine(line);
            }
            catch (ObjectDisposedException)
            {
                // the process stopped meanwhile
            }
        }
    }

    private static void Kill(Process process)
    {
        try
        {
            process.Kill(entireProcessTree: true);
        }
        catch (Exception e) when (e is InvalidOperationException or Win32Exception)
        {
            // it ended already
        }
    }
}
