using Dara.Clients.Sdk.Api;
using Dara.Clients.Sdk.Common;
using Dara.Clients.Sdk.Events;
using Dara.Clients.Sdk.Events.ToolCalls;
using Dara.Clients.Sdk.Plugins.Execution;
using Dara.Clients.Sdk.Plugins.Runtime;
using Dara.Contracts.Groups.Responses;
using Microsoft.Extensions.Logging;

namespace Dara.Clients.Sdk.ToolCalls;

// the tool calls of this client over http: a signal of the hub, a new connection and the end of a synchronization of the
// plugins read the waiting calls (after the synchronization), a call of a method the manifest does not give (unknown,
// disabled, removed) is rejected, any other runs in the executor of its installation in the background and the sender
// sends its result. One reading runs at a time; a request during one asks for exactly one more. A call seen before (the
// last 1000) is skipped, so a call that runs or was answered never runs twice
internal sealed class ToolCallRunner : IAsyncDisposable
{
    private const int SeenLimit = 1000;

    private readonly PluginRuntime _plugins;
    private readonly DaraApi _api;
    private readonly ToolCallResultSender _sender;
    private readonly Action<DaraClientEvent> _raise;
    private readonly ILogger _logger;
    private readonly CancellationTokenSource _stop = new();
    private readonly CoalescingWork _fetch;
    private readonly HashSet<Guid> _seen = [];
    private readonly Queue<Guid> _seenOrder = new();
    private readonly HashSet<Task> _running = [];

    public ToolCallRunner(PluginRuntime plugins, DaraApi api, Action<DaraClientEvent> raise, ILogger<ToolCallRunner> logger)
    {
        _plugins = plugins;
        _api = api;
        _raise = raise;
        _logger = logger;
        _sender = new ToolCallResultSender(api, raise, logger, _stop.Token);
        _fetch = new CoalescingWork(FetchAsync, e => _logger.LogWarning("The tool calls could not be read: {Message}", e.Message), _stop.Token);
    }

    public void RequestFetch()
    {
        _fetch.Request();
    }

    // waits for the reading of the calls, the methods that run and the answers on their way (a test, a clean stop)
    public async Task WhenIdleAsync(CancellationToken cancellationToken = default)
    {
        await _fetch.WhenIdleAsync(cancellationToken);
        while (true)
        {
            Task[] running;
            lock (_running)
                running = _running.ToArray();
            if (running.Length == 0)
                return;

            await Task.WhenAll(running).WaitAsync(cancellationToken);
        }
    }

    public async ValueTask DisposeAsync()
    {
        await _stop.CancelAsync();
        try
        {
            await WhenIdleAsync().WaitAsync(TimeSpan.FromSeconds(5));
        }
        catch (TimeoutException)
        {
            _logger.LogWarning("Tool calls still run while the client stops");
        }

        _stop.Dispose();
    }

    private async Task FetchAsync(CancellationToken cancellationToken)
    {
        // a call of a plugin installed a moment ago needs its release loaded first
        await _plugins.WhenIdleAsync(cancellationToken);
        var calls = (await _api.ToolCalls.GetAssignedAsync(cancellationToken)).Items;
        foreach (var call in calls)
            Accept(call);
    }

    private void Accept(AssignedToolCallResponse call)
    {
        lock (_seen)
        {
            if (!_seen.Add(call.ToolCallId))
                return;

            _seenOrder.Enqueue(call.ToolCallId);
            if (_seenOrder.Count > SeenLimit)
                _seen.Remove(_seenOrder.Dequeue());
        }

        var function = _plugins.FindFunction(call.InstallationId, call.MethodKey);
        if (function is null)
        {
            var reason = $"{call.MethodKey} is not available on this client (disabled, removed or unknown)";
            _raise(new ToolCallRejected(call.ToolCallId, call.MethodKey, reason));
            Track(_sender.RejectAsync(call.ToolCallId, reason));
            return;
        }

        Track(Task.Run(() => RunAsync(call, function), CancellationToken.None));
    }

    private void Track(Task work)
    {
        lock (_running)
            _running.Add(work);
        _ = work.ContinueWith(t =>
        {
            lock (_running)
                _running.Remove(t);
        }, TaskScheduler.Default);
    }

    // never throws: a stop of the client ends the call without an answer
    private async Task RunAsync(AssignedToolCallResponse call, LoadedFunction function)
    {
        _raise(new ToolCallStarted(call.ToolCallId, call.AgentRunId, function.MethodKey));
        _logger.LogInformation("Tool call {ToolCallId}: {Method} starts", call.ToolCallId, function.MethodKey);

        FunctionOutcome outcome;
        try
        {
            outcome = await function.Executor.InvokeAsync(new FunctionInvocation(call.ToolCallId, call.InstallationId, function.MethodKey,
                function.TypeFullName, function.MethodName, call.ArgumentsJson), _stop.Token);
        }
        catch (OperationCanceledException) when (_stop.IsCancellationRequested)
        {
            return;
        }
        catch (Exception e)
        {
            outcome = new FunctionOutcome(false, null, $"{e.GetType().Name}: {e.Message}");
        }

        var result = ToolCallResultSender.Limit(outcome);
        _raise(new ToolCallEnded(call.ToolCallId, function.MethodKey, result.Succeeded, result.ResultJson, result.Error));
        await _sender.ReportAsync(call.ToolCallId, result);
    }
}
