using System.Collections.Concurrent;
using Dara.Clients.Sdk.Events.Plugins;
using Dara.Clients.Sdk.Plugins.Execution.Isolated.Protocol;
using Microsoft.Extensions.Logging;

namespace Dara.Clients.Sdk.Plugins.Execution.Isolated;

// the isolated modes on the side of the app: one process per installation loads the release and runs its methods, this
// side passes the messages and matches the answers by ToolCallId. A new release starts a new process, which takes the
// calls from then on, so a release that cannot load leaves the old one running; the old process stops when its last call
// ended. New settings go to the same process. A process that ends by itself (a closed window, a crash of the plugin) fails
// the calls that wait for it and starts again at the next call, at most three times a minute; after that the installation
// stays Failed until a synchronization loads it again
internal sealed class IsolatedPluginExecutor : IPluginExecutor
{
    private const int MaxRestarts = 3;
    private const string GaveUp = "the plugin process ended too often, a synchronization of the plugins starts it again";

    private static readonly TimeSpan RestartWindow = TimeSpan.FromMinutes(1);
    private static readonly TimeSpan LoadTimeout = TimeSpan.FromSeconds(10);

    // a method that ignores its cancel for this long holds no old process any more; the runner of the calls gives up before
    private static readonly TimeSpan CancelGrace = TimeSpan.FromSeconds(10);

    private readonly Guid _installationId;
    private readonly string _pluginName;
    private readonly IReadOnlyList<string> _command;
    private readonly string _workFolder;
    private readonly bool _hasWindow;
    private readonly KillOnCloseJob? _job;
    private readonly Action<PluginProcessExited> _exited;
    private readonly ILogger _logger;
    private readonly SemaphoreSlim _gate = new(1, 1);

    // the starts after an end of the process within the last minute; under its own lock
    private readonly Queue<DateTime> _restarts = new();
    private bool _gaveUp;

    // the release goes to every new process; all three change under the gate
    private volatile Running? _running;
    private LoadReleaseMessage? _release;
    // the processes of older releases that still run a call
    private readonly List<(Running Running, Task Stopped)> _leaving = [];

    // one for all the processes, because an old and a new one may write at once; from the first start, null with a window
    private ConsoleLog? _console;

    // workFolder is the working directory of the process; hasWindow (only on Windows) shows its output in a window of its
    // own instead of console.log there; exited gets every end of a process that was not asked for
    public IsolatedPluginExecutor(Guid installationId, string pluginName, IReadOnlyList<string> command, string workFolder, bool hasWindow,
        KillOnCloseJob? job, Action<PluginProcessExited> exited, ILogger logger)
    {
        _installationId = installationId;
        _pluginName = pluginName;
        _command = command;
        _workFolder = workFolder;
        _hasWindow = hasWindow;
        _job = job;
        _exited = exited;
        _logger = logger;
    }

    public async Task<IReadOnlyDictionary<string, string>> LoadAsync(PluginRelease release, CancellationToken cancellationToken)
    {
        var message = new LoadReleaseMessage(release.InstallationId, release.PluginName, release.Hash, release.AssemblyPath, release.Methods);
        await _gate.WaitAsync(cancellationToken);
        try
        {
            var running = _running;
            if (running is { HasEnded: false } && running.Hash == release.Hash)
            {
                var problems = await LoadInAsync(running, message, cancellationToken);
                _release = message;
                return problems;
            }

            var (started, startedProblems) = await StartAsync(message, cancellationToken);
            _running = started;
            _release = message;
            lock (_restarts)
            {
                _restarts.Clear();
                _gaveUp = false;
            }

            _leaving.RemoveAll(old => old.Stopped.IsCompleted);
            if (running != null)
            {
                var stopped = StopAfterCallsAsync(running);
                // an idle process is gone when the new release is loaded
                if (running.IsClosed)
                    await stopped;
                else
                    _leaving.Add((running, stopped));
            }

            return startedProblems;
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<FunctionOutcome> InvokeAsync(FunctionInvocation invocation, CancellationToken cancellationToken)
    {
        var call = new TaskCompletionSource<InvokeResultMessage>(TaskCreationOptions.RunContinuationsAsynchronously);
        Running? running;
        do
        {
            try
            {
                running = await EnsureRunningAsync(cancellationToken);
            }
            catch (Exception e) when (e is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
            {
                return Failed(e.Message);
            }

            if (running is null)
                return Failed($"{invocation.MethodKey} is not loaded on this client");
        }
        // a new release took over in this moment, its process gets the call
        while (!running.TryAdd(invocation.ToolCallId, call));

        if (running.EndReason is { } ended)
            running.Fail(invocation.ToolCallId, ended);

        try
        {
            await running.Process.SendAsync(new InvokeMessage(invocation.ToolCallId, invocation.MethodKey, invocation.ArgumentsJson),
                CancellationToken.None);
        }
        catch (Exception e)
        {
            running.Fail(invocation.ToolCallId, $"the plugin process did not take the call: {e.Message}");
        }

        // the plugin gets the cancel and still answers
        await using var registration = cancellationToken.Register(() => _ = CancelAsync(running, invocation.ToolCallId));
        var result = await call.Task;
        return new FunctionOutcome(result.Succeeded, result.ResultJson, result.Error);
    }

    // the process gets a shutdown, 5 s and then it is killed; its calls are cancelled
    public async Task UnloadAsync()
    {
        await _gate.WaitAsync();
        try
        {
            _release = null;
            var running = _running;
            _running = null;
            await Task.WhenAll(_leaving.Select(old => StopAsync(old.Running)));
            await Task.WhenAll(_leaving.Select(old => old.Stopped));
            _leaving.Clear();
            if (running != null)
                await StopAsync(running);
        }
        finally
        {
            _gate.Release();
        }
    }

    public async ValueTask DisposeAsync()
    {
        await UnloadAsync();
        _console?.Dispose();
    }

    // the process that runs; a process that ended starts again, null when nothing is loaded
    private async Task<Running?> EnsureRunningAsync(CancellationToken cancellationToken)
    {
        if (_running is { HasEnded: false } running)
            return running;

        await _gate.WaitAsync(cancellationToken);
        try
        {
            if (_running is { HasEnded: false } current)
                return current;
            if (_release is null)
                return null;

            lock (_restarts)
            {
                if (!CanRestart())
                    throw new InvalidOperationException(GaveUp);
                _restarts.Enqueue(DateTime.UtcNow);
            }

            var (started, _) = await StartAsync(_release, cancellationToken);
            _running = started;
            _logger.LogInformation("The process of {Plugin} started again", _pluginName);
            return started;
        }
        finally
        {
            _gate.Release();
        }
    }

    // a process with the release loaded; a process that does not load it is stopped
    private async Task<(Running Running, IReadOnlyDictionary<string, string> Problems)> StartAsync(LoadReleaseMessage release,
        CancellationToken cancellationToken)
    {
        Directory.CreateDirectory(_workFolder);
        if (!_hasWindow)
            _console ??= new ConsoleLog(Path.Combine(_workFolder, "console.log"));

        var process = await PluginProcess.StartAsync(_command, _workFolder, _console, _job, _logger, cancellationToken);
        var running = new Running(process, release.Hash);
        running.Reader = ReadAsync(running);
        try
        {
            return (running, await LoadInAsync(running, release, cancellationToken));
        }
        catch
        {
            await StopAsync(running);
            throw;
        }
    }

    private static async Task<IReadOnlyDictionary<string, string>> LoadInAsync(Running running, LoadReleaseMessage release,
        CancellationToken cancellationToken)
    {
        var loaded = new TaskCompletionSource<ReleaseLoadedMessage>(TaskCreationOptions.RunContinuationsAsynchronously);
        running.Loading = loaded;
        if (running.EndReason is { } ended)
            throw new IOException(ended);

        await running.Process.SendAsync(release, cancellationToken);
        ReleaseLoadedMessage answer;
        try
        {
            answer = await loaded.Task.WaitAsync(LoadTimeout, cancellationToken);
        }
        catch (TimeoutException)
        {
            throw new TimeoutException($"the plugin process did not load the release within {LoadTimeout.TotalSeconds:0} s");
        }

        if (answer.Error is null)
            return answer.Problems;

        throw answer.IsTransient ? new IOException(answer.Error) : new InvalidDataException(answer.Error);
    }

    // reads the answers until the pipe ends; then the process is stopped, everything that waits for it fails and an end
    // nobody asked for is reported
    private async Task ReadAsync(Running running)
    {
        try
        {
            while (await running.Process.ReadAsync(CancellationToken.None) is { } message)
            {
                switch (message)
                {
                    case ReleaseLoadedMessage loaded:
                        running.Loading?.TrySetResult(loaded);
                        break;
                    case InvokeResultMessage result when running.Calls.TryRemove(result.ToolCallId, out var call):
                        call.TrySetResult(result);
                        break;
                }
            }
        }
        catch (Exception e)
        {
            if (!running.Stopping)
                _logger.LogDebug("The pipe of {Plugin} broke: {Message}", _pluginName, e.Message);
        }

        var exitCode = await running.Process.StopAsync();
        var reason = $"the plugin process ended (exit code {exitCode})";
        running.EndReason = reason;
        running.Loading?.TrySetException(new IOException(reason));
        foreach (var toolCallId in running.Calls.Keys)
            running.Fail(toolCallId, reason);

        if (running.Stopping || _running != running)
            return;

        bool willRestart;
        lock (_restarts)
            willRestart = CanRestart();

        _logger.LogWarning("The process of {Plugin} ended with exit code {ExitCode}", _pluginName, exitCode);
        _exited(new PluginProcessExited(_installationId, _pluginName, exitCode, willRestart));
    }

    // under the lock of _restarts; three starts within a minute and the executor gives up until the next load
    private bool CanRestart()
    {
        while (_restarts.Count > 0 && DateTime.UtcNow - _restarts.Peek() > RestartWindow)
            _restarts.Dequeue();

        if (_restarts.Count >= MaxRestarts)
            _gaveUp = true;

        return !_gaveUp;
    }

    // no call is lost to a new release: the process ends after the calls it has
    private static async Task StopAfterCallsAsync(Running running)
    {
        while (!running.TryClose())
            await Task.WhenAll(running.Calls.Values.Select(call => call.Task));

        await StopAsync(running);
    }

    private static async Task StopAsync(Running running)
    {
        running.Stopping = true;
        await running.Process.StopAsync();
        await running.Reader;
    }

    private static async Task CancelAsync(Running running, Guid toolCallId)
    {
        try
        {
            await running.Process.SendAsync(new CancelMessage(toolCallId), CancellationToken.None);
        }
        catch (Exception e) when (e is IOException or ObjectDisposedException or InvalidOperationException)
        {
            // the process ended, its end fails the call
            return;
        }

        await Task.Delay(CancelGrace);
        running.Fail(toolCallId, "the method does not react to its cancel, its result is lost");
    }

    private static FunctionOutcome Failed(string error)
    {
        return new FunctionOutcome(false, null, error);
    }

    // one process of the installation with the calls that wait for its answers
    private sealed class Running(PluginProcess process, string hash)
    {
        public volatile TaskCompletionSource<ReleaseLoadedMessage>? Loading;
        public volatile bool Stopping;
        public volatile string? EndReason;

        public PluginProcess Process { get; } = process;
        public string Hash { get; } = hash;
        public ConcurrentDictionary<Guid, TaskCompletionSource<InvokeResultMessage>> Calls { get; } = new();
        public Task Reader { get; set; } = Task.CompletedTask;
        public bool HasEnded => EndReason != null;
        public bool IsClosed { get; private set; }

        // false when the process takes no more calls
        public bool TryAdd(Guid toolCallId, TaskCompletionSource<InvokeResultMessage> call)
        {
            lock (Calls)
            {
                if (!IsClosed)
                    Calls[toolCallId] = call;
                return !IsClosed;
            }
        }

        // false while a call runs
        public bool TryClose()
        {
            lock (Calls)
                return IsClosed = Calls.IsEmpty;
        }

        // nothing for a call that ended
        public void Fail(Guid toolCallId, string reason)
        {
            if (Calls.TryRemove(toolCallId, out var call))
                call.TrySetResult(new InvokeResultMessage(toolCallId, false, null, reason));
        }
    }
}
