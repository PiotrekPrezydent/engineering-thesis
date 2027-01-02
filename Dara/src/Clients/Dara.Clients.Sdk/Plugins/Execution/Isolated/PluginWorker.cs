using System.Collections.Concurrent;
using System.Collections.Frozen;
using System.Diagnostics;
using System.Globalization;
using System.IO.Pipes;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text.Json;
using Dara.Clients.Sdk.Plugins.Execution.Invocation;
using Dara.Clients.Sdk.Plugins.Execution.Isolated.Protocol;
using Dara.Clients.Sdk.Plugins.Files;
using Dara.Clients.Sdk.Plugins.Loading;
using Dara.Clients.Sdk.ToolCalls;
using Dara.Contracts.Plugins.Responses;

namespace Dara.Clients.Sdk.Plugins.Execution.Isolated;

// the loop of the process of a plugin: it connects to the pipe of the app, loads the release it gets (the file checked
// against the hash, the methods with the values of the settings), runs the calls in parallel, each on a new instance of
// its class, and shows every call in its console (Class.Method with the arguments, then the result or the error). It ends
// after a shutdown, when the pipe ends or, off Windows, when the app is gone; on Windows the job object of the app ends it
internal sealed class PluginWorker
{
    private const int ConnectTimeoutMilliseconds = 10_000;
    private const int ShownLength = 500;

    private static readonly TimeSpan ParentCheck = TimeSpan.FromSeconds(2);
    private static readonly TimeSpan CallsAfterShutdown = TimeSpan.FromSeconds(3);

    private readonly PipeFraming _pipe;
    private readonly CancellationTokenSource _shutdown = new();
    private readonly ConcurrentDictionary<Guid, CancellationTokenSource> _calls = new();
    private readonly ConcurrentDictionary<Task, byte> _running = new();

    // only the loop of the pipe touches the context; the map of methods is replaced as a whole
    private PluginLoadContext? _context;
    private volatile FrozenDictionary<string, Method> _methods = FrozenDictionary<string, Method>.Empty;

    private PluginWorker(PipeFraming pipe)
    {
        _pipe = pipe;
    }

    private static string Now => DateTime.Now.ToString("HH:mm:ss", CultureInfo.InvariantCulture);

    // the exit code of the process
    public static async Task<int> RunAsync(string pipeName, int parentId)
    {
        // the app reads the output without a window as UTF-8
        if (Console.IsOutputRedirected)
        {
            Console.SetOut(new StreamWriter(Console.OpenStandardOutput()) { AutoFlush = true });
            Console.SetError(new StreamWriter(Console.OpenStandardError()) { AutoFlush = true });
        }

        await using var stream = new NamedPipeClientStream(".", pipeName, PipeDirection.InOut, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
        try
        {
            await stream.ConnectAsync(ConnectTimeoutMilliseconds);
        }
        catch (TimeoutException)
        {
            Console.Error.WriteLine($"the app did not open the pipe {pipeName} within 10 s");
            return 3;
        }

        var worker = new PluginWorker(new PipeFraming(stream));
        if (OperatingSystem.IsWindows())
            return await worker.ServeAsync();

        // ctrl+c in the terminal of the app reaches this process too, but the app may only cancel a command with it
        using var interrupt = PosixSignalRegistration.Create(PosixSignal.SIGINT, context => context.Cancel = true);
        _ = worker.WatchParentAsync(parentId);
        return await worker.ServeAsync();
    }

    private async Task<int> ServeAsync()
    {
        Console.WriteLine($"{Now} Dara plugin process {Environment.ProcessId}, waiting for its release");
        try
        {
            while (await _pipe.ReadAsync(_shutdown.Token) is { } message)
            {
                switch (message)
                {
                    case LoadReleaseMessage load:
                        await _pipe.WriteAsync(Load(load), _shutdown.Token);
                        break;
                    case InvokeMessage invoke:
                        Start(invoke);
                        break;
                    case CancelMessage cancel:
                        Cancel(cancel.ToolCallId);
                        break;
                    case ShutdownMessage:
                        Console.WriteLine($"{Now} the app stops the plugin");
                        return await StopAsync();
                }
            }

            Console.WriteLine($"{Now} the app closed the pipe");
        }
        catch (OperationCanceledException) when (_shutdown.IsCancellationRequested)
        {
            Console.WriteLine($"{Now} the app is gone");
        }
        catch (Exception e) when (e is IOException or InvalidDataException or JsonException)
        {
            Console.WriteLine($"{Now} the pipe broke: {e.Message}");
        }

        return await StopAsync();
    }

    // the same hash again only takes the new values of the settings
    private ReleaseLoadedMessage Load(LoadReleaseMessage load)
    {
        try
        {
            var context = _context;
            if (context is null || context.Hash != load.Hash)
            {
                var bytes = File.ReadAllBytes(load.AssemblyPath);
                if (PluginFileStore.Hash(bytes) != load.Hash)
                    throw new InvalidDataException("the file does not have the hash of the release");

                var loaded = PluginLoadContext.LoadRelease(load.Hash, bytes);
                _methods = FrozenDictionary<string, Method>.Empty;
                context?.Unload();
                context = loaded;
                _context = loaded;
                if (OperatingSystem.IsWindows() && !Console.IsOutputRedirected)
                    Console.Title = $"{load.PluginName} {load.Hash[..8]}";
                Console.WriteLine($"{Now} {load.PluginName}, release {load.Hash[..12]}");
            }

            var methods = new Dictionary<string, Method>(StringComparer.Ordinal);
            var problems = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var function in load.Methods)
            {
                var resolved = FunctionResolver.Resolve(context.Assembly, function, out var problem);
                if (resolved is null)
                    problems[function.MethodKey] = problem!;
                else
                    methods[function.MethodKey] = new Method(resolved.Value.Type, resolved.Value.Method, ValuesOf(function.DefaultValues),
                        ValuesOf(function.FixedValues));
            }

            _methods = methods.ToFrozenDictionary(StringComparer.Ordinal);
            if (load.Methods.Count > 0)
                Console.WriteLine($"{Now} {methods.Count} of {load.Methods.Count} methods ready");
            foreach (var (methodKey, problem) in problems)
                Console.WriteLine($"{Now} {methodKey}: {problem}");

            return new ReleaseLoadedMessage(problems, null);
        }
        catch (Exception e)
        {
            Console.WriteLine($"{Now} the release could not be loaded: {e.Message}");
            return new ReleaseLoadedMessage(new Dictionary<string, string>(), e.Message, LoadFailure.IsTransient(e));
        }
    }

    // the call is known before the next message is read, so a cancel right after it finds it; it runs on the thread pool
    private void Start(InvokeMessage invoke)
    {
        Show(invoke.ToolCallId, $"{invoke.MethodKey} {Shorten(invoke.ArgumentsJson)}");
        _methods.TryGetValue(invoke.MethodKey, out var method);
        var call = CancellationTokenSource.CreateLinkedTokenSource(_shutdown.Token);
        _calls[invoke.ToolCallId] = call;
        Track(Task.Run(() => InvokeAsync(invoke, method, call)));
    }

    // never throws: every call answers, an answer longer than a frame becomes a failure and only a broken pipe loses it
    private async Task InvokeAsync(InvokeMessage invoke, Method? method, CancellationTokenSource call)
    {
        FunctionOutcome outcome;
        try
        {
            outcome = method is null
                ? new FunctionOutcome(false, null, $"{invoke.MethodKey} is not loaded in the plugin process")
                : await FunctionInvoker.InvokeAsync(method.Type, method.Info, invoke.ArgumentsJson, method.DefaultValues, method.FixedValues,
                    call.Token);
        }
        catch (Exception e)
        {
            outcome = new FunctionOutcome(false, null, $"{e.GetType().Name}: {e.Message}");
        }
        finally
        {
            _calls.TryRemove(invoke.ToolCallId, out _);
            call.Dispose();
        }

        // the frame of the pipe holds a result the server takes, a longer one becomes the same failure as in the app
        var result = ToolCallResultSender.Limit(outcome);
        Show(invoke.ToolCallId, result.Succeeded ? $"-> {Shorten(result.ResultJson ?? "(no result)")}" : $"failed: {result.Error}");
        try
        {
            await AnswerAsync(new InvokeResultMessage(invoke.ToolCallId, result.Succeeded, result.ResultJson, result.Error));
        }
        catch (InvalidDataException e)
        {
            // the escaping of the json made the frame longer than the pipe takes
            Show(invoke.ToolCallId, $"failed: {e.Message}");
            await AnswerAsync(new InvokeResultMessage(invoke.ToolCallId, false, null, $"the result does not fit in the pipe: {e.Message}"));
        }
    }

    private async Task AnswerAsync(InvokeResultMessage answer)
    {
        try
        {
            await _pipe.WriteAsync(answer, CancellationToken.None);
        }
        catch (Exception e) when (e is IOException or ObjectDisposedException)
        {
            // the app is gone, nobody waits for the answer
        }
    }

    private void Cancel(Guid toolCallId)
    {
        if (!_calls.TryGetValue(toolCallId, out var call))
            return;

        Show(toolCallId, "cancelled by the app");
        try
        {
            // async, because a callback of the method may block or throw and the next messages must not wait for it
            _ = call.CancelAsync();
        }
        catch (ObjectDisposedException)
        {
            // the call ended meanwhile
        }
    }

    // cancels the calls that run and gives them a moment to answer
    private async Task<int> StopAsync()
    {
        _ = _shutdown.CancelAsync();
        try
        {
            await Task.WhenAll(_running.Keys).WaitAsync(CallsAfterShutdown);
        }
        catch (TimeoutException)
        {
            Console.WriteLine($"{Now} calls still run, the plugin process ends anyway");
        }

        return 0;
    }

    private void Track(Task call)
    {
        _running[call] = 0;
        _ = call.ContinueWith(t => _running.TryRemove(t, out _), TaskScheduler.Default);
    }

    private async Task WatchParentAsync(int parentId)
    {
        try
        {
            using var timer = new PeriodicTimer(ParentCheck);
            while (await timer.WaitForNextTickAsync(_shutdown.Token))
            {
                if (IsRunning(parentId))
                    continue;

                await _shutdown.CancelAsync();
                return;
            }
        }
        catch (OperationCanceledException)
        {
            // the plugin stops anyway
        }
    }

    private static bool IsRunning(int processId)
    {
        try
        {
            using var process = Process.GetProcessById(processId);
            return !process.HasExited;
        }
        catch (Exception e) when (e is ArgumentException or InvalidOperationException)
        {
            return false;
        }
    }

    private static void Show(Guid toolCallId, string text)
    {
        Console.WriteLine($"{Now} [{toolCallId.ToString("N")[..8]}] {text}");
    }

    private static string Shorten(string text)
    {
        return text.Length <= ShownLength ? text : $"{text[..ShownLength]}...";
    }

    private static IReadOnlyDictionary<string, string> ValuesOf(IReadOnlyList<ManifestValueResponse> values)
    {
        return values.ToDictionary(v => v.ParameterName, v => v.ValueJson, StringComparer.Ordinal);
    }

    private sealed record Method(
        Type Type,
        MethodInfo Info,
        IReadOnlyDictionary<string, string> DefaultValues,
        IReadOnlyDictionary<string, string> FixedValues);
}
