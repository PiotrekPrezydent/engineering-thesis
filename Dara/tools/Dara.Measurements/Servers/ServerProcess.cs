using System.Diagnostics;
using Dara.Clients.Sdk.Plugins.Execution.Isolated;

namespace Dara.Measurements.Servers;

// one program of the servers with its output in a log file; it dies with this program, also when this one is killed
public sealed class ServerProcess : IAsyncDisposable
{
    private static readonly KillOnCloseJob Job = KillOnCloseJob.Create();

    private readonly Process _process;
    private readonly StreamWriter _log;
    private readonly Queue<string> _lastLines = new();

    private ServerProcess(string program, IReadOnlyList<string> arguments, IReadOnlyDictionary<string, string> environment, string logPath)
    {
        Name = Path.GetFileNameWithoutExtension(program);
        _log = new StreamWriter(new FileStream(logPath, FileMode.Append, FileAccess.Write, FileShare.Read)) { AutoFlush = true };
        var start = new ProcessStartInfo(program, arguments)
        {
            WorkingDirectory = Path.GetDirectoryName(program)!,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true
        };
        start.Environment.Remove(SqlServer.Variable);
        foreach (var (name, value) in environment)
            start.Environment[name] = value;

        _process = new Process { StartInfo = start };
        _process.OutputDataReceived += (_, e) => Write(e.Data);
        _process.ErrorDataReceived += (_, e) => Write(e.Data);
    }

    public string Name { get; }

    public static ServerProcess Start(string program, IReadOnlyList<string> arguments, IReadOnlyDictionary<string, string> environment, string logPath)
    {
        var server = new ServerProcess(program, arguments, environment, logPath);
        server._process.Start();
        Job.TryAdd(server._process);
        server._process.BeginOutputReadLine();
        server._process.BeginErrorReadLine();
        return server;
    }

    public void ThrowIfEnded()
    {
        if (_process.HasExited)
            throw new InvalidOperationException($"{Name} ended with {_process.ExitCode}:\n{LastLines()}");
    }

    public async Task WaitForSuccessAsync(CancellationToken cancellationToken)
    {
        await _process.WaitForExitAsync(cancellationToken);
        if (_process.ExitCode != 0)
            throw new InvalidOperationException($"{Name} ended with {_process.ExitCode}:\n{LastLines()}");
    }

    public async ValueTask DisposeAsync()
    {
        if (!_process.HasExited)
        {
            _process.Kill(entireProcessTree: true);
            await _process.WaitForExitAsync();
        }

        _process.Dispose();
        lock (_lastLines)
            _log.Dispose();
    }

    private void Write(string? line)
    {
        if (line is null)
            return;

        lock (_lastLines)
        {
            if (_log.BaseStream is null)
                return;

            _log.WriteLine(line);
            _lastLines.Enqueue(line);
            if (_lastLines.Count > 15)
                _lastLines.Dequeue();
        }
    }

    private string LastLines()
    {
        lock (_lastLines)
            return string.Join('\n', _lastLines);
    }
}
