using System.Net;
using System.Text;
using System.Text.Json;
using Dara.Clients.Sdk.Api;
using Dara.Clients.Sdk.Api.Http;
using Dara.Clients.Sdk.Events;
using Dara.Clients.Sdk.Events.ToolCalls;
using Dara.Clients.Sdk.Plugins;
using Dara.Contracts.Groups.Requests;
using Dara.Contracts.Groups.Responses;
using Dara.Contracts.Groups.Values;
using Microsoft.Extensions.Logging;

namespace Dara.Clients.Sdk.Steps;

// the tool calls of this client: a signal of the hub or a new connection reads the waiting calls over http (after the
// plugins are synchronized), a call of a method the manifest does not give is rejected, any other runs in the background
// and its result goes over http, again after a failure of the network or the server. One reading runs at a time; a
// signal during one asks for exactly one more. A call seen before does not run twice; results do not outlive a restart
// of the client
internal sealed class StepExecutor : IAsyncDisposable
{
    private const int SeenLimit = 1000;
    private static readonly TimeSpan[] RetryDelays =
        [TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(10), TimeSpan.FromSeconds(30)];
    private const int MaxAttempts = 20;

    private readonly PluginRuntime _plugins;
    private readonly DaraApi _api;
    private readonly Action<DaraClientEvent> _raise;
    private readonly ILogger _logger;
    private readonly CancellationTokenSource _stop = new();
    private readonly HashSet<Guid> _seen = [];
    private readonly Queue<Guid> _seenOrder = new();
    private readonly HashSet<Task> _running = [];
    // 0 idle, 1 reading, 2 reading and one more asked for
    private int _state;
    private Task _reading = Task.CompletedTask;

    public StepExecutor(PluginRuntime plugins, DaraApi api, Action<DaraClientEvent> raise, ILogger<StepExecutor> logger)
    {
        _plugins = plugins;
        _api = api;
        _raise = raise;
        _logger = logger;
    }

    public void RequestFetch()
    {
        while (true)
        {
            var state = Volatile.Read(ref _state);
            if (state == 2)
                return;

            if (Interlocked.CompareExchange(ref _state, state + 1, state) != state)
                continue;

            if (state == 0)
                _reading = Task.Run(FetchLoopAsync, CancellationToken.None);
            return;
        }
    }

    // waits for the reading of the calls, the methods and the results that are on their way (tests, a clean stop)
    public async Task WhenIdleAsync(CancellationToken cancellationToken = default)
    {
        while (Volatile.Read(ref _state) != 0)
        {
            await Task.Yield();
            await _reading.WaitAsync(cancellationToken);
        }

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

    private async Task FetchLoopAsync()
    {
        do
        {
            try
            {
                await FetchAsync(_stop.Token);
            }
            catch (OperationCanceledException) when (_stop.IsCancellationRequested)
            {
                Volatile.Write(ref _state, 0);
                return;
            }
            catch (Exception e)
            {
                _logger.LogWarning("The tool calls could not be read: {Message}", e.Message);
            }
        }
        // 1 to 0 ends, 2 to 1 reads once more
        while (Interlocked.Decrement(ref _state) > 0);
    }

    private async Task FetchAsync(CancellationToken cancellationToken)
    {
        // a call of a plugin installed a moment ago needs its release loaded first
        await _plugins.WhenIdleAsync(cancellationToken);
        var calls = (await _api.ToolCalls.GetAssignedAsync(cancellationToken)).Items;
        foreach (var call in calls)
            await AcceptAsync(call, cancellationToken);
    }

    private async Task AcceptAsync(AssignedToolCallResponse call, CancellationToken cancellationToken)
    {
        LoadedFunction? function;
        lock (_seen)
        {
            if (_seen.Contains(call.ToolCallId))
                return;

            function = _plugins.FindFunction(call.InstallationId, call.MethodKey);
            if (function is not null)
            {
                _seen.Add(call.ToolCallId);
                _seenOrder.Enqueue(call.ToolCallId);
                if (_seenOrder.Count > SeenLimit)
                    _seen.Remove(_seenOrder.Dequeue());
            }
        }

        if (function is null)
        {
            var reason = $"{call.MethodKey} is not available on this client (disabled, removed or unknown)";
            _raise(new ToolCallRejected(call.ToolCallId, call.MethodKey, reason));
            await SendAsync(call.ToolCallId, () => _api.ToolCalls.RejectAsync(call.ToolCallId, reason, cancellationToken));
            return;
        }

        var run = Task.Run(() => RunAsync(call, function), CancellationToken.None);
        lock (_running)
            _running.Add(run);
        _ = run.ContinueWith(t =>
        {
            lock (_running)
                _running.Remove(t);
        }, TaskScheduler.Default);
    }

    private async Task RunAsync(AssignedToolCallResponse call, LoadedFunction function)
    {
        _raise(new ToolCallStarted(call.ToolCallId, call.AgentRunId, function.MethodKey));
        _logger.LogInformation("Tool call {ToolCallId}: {Method} starts", call.ToolCallId, function.MethodKey);

        FunctionOutcome outcome;
        try
        {
            var arguments = ReadArguments(call.ArgumentsJson);
            var values = ArgumentBinder.Bind(function.Method, arguments, function.DefaultValues, function.FixedValues, _stop.Token);
            outcome = await FunctionInvoker.InvokeAsync(function.Type, function.Method, values);
        }
        catch (ArgumentBindingException e)
        {
            outcome = new FunctionOutcome(false, null, e.Message);
        }

        var result = Limit(outcome);
        _raise(new ToolCallEnded(call.ToolCallId, function.MethodKey, result.Succeeded, result.ResultJson, result.Error));
        await SendAsync(call.ToolCallId, () => _api.ToolCalls.ReportResultAsync(call.ToolCallId, result, _stop.Token));
    }

    // the arguments of the model are one json object, a parameter per property
    private static IReadOnlyDictionary<string, JsonElement> ReadArguments(string argumentsJson)
    {
        try
        {
            using var document = JsonDocument.Parse(string.IsNullOrWhiteSpace(argumentsJson) ? "{}" : argumentsJson);
            if (document.RootElement.ValueKind != JsonValueKind.Object)
                throw new ArgumentBindingException("the arguments are not a json object");

            return document.RootElement.EnumerateObject().ToDictionary(p => p.Name, p => p.Value.Clone(), StringComparer.Ordinal);
        }
        catch (JsonException e)
        {
            throw new ArgumentBindingException($"the arguments are not json: {e.Message}");
        }
    }

    // the server takes at most ToolCallResultLimits: a longer error is cut, a longer result is a failure
    private static ReportToolCallResultRequest Limit(FunctionOutcome outcome)
    {
        if (outcome.Succeeded)
        {
            var json = outcome.Result?.GetRawText();
            var length = json is null ? 0 : Encoding.UTF8.GetByteCount(json);
            return length <= ToolCallResultLimits.MaxResultJsonLength
                ? new ReportToolCallResultRequest(true, json, null)
                : new ReportToolCallResultRequest(false, null,
                    $"the result has {length} bytes of json, more than {ToolCallResultLimits.MaxResultJsonLength}");
        }

        var error = string.IsNullOrWhiteSpace(outcome.Error) ? "the function failed" : outcome.Error;
        return new ReportToolCallResultRequest(false, null,
            error.Length > ToolCallResultLimits.MaxErrorLength ? error[..ToolCallResultLimits.MaxErrorLength] : error);
    }

    private async Task SendAsync(Guid toolCallId, Func<Task> send)
    {
        for (var attempt = 0; attempt < MaxAttempts; attempt++)
        {
            try
            {
                await send();
                return;
            }
            catch (DaraApiException e) when ((int)e.StatusCode < 500)
            {
                // 404 a call of another client or unknown, 409 a call that ended (a timeout, a cancel, a second answer)
                _logger.LogWarning("The answer to tool call {ToolCallId} was refused: {Message}", toolCallId, e.Message);
                _raise(new ToolCallResultNotDelivered(toolCallId,
                    e.StatusCode == HttpStatusCode.Conflict ? $"the call takes no answer any more: {e.Message}" : e.Message));
                return;
            }
            catch (Exception e) when (e is DaraApiException or HttpRequestException or TaskCanceledException && !_stop.IsCancellationRequested)
            {
                _logger.LogWarning("The answer to tool call {ToolCallId} could not be sent ({Message}), trying again", toolCallId, e.Message);
            }
            catch (OperationCanceledException)
            {
                return;
            }

            try
            {
                await Task.Delay(RetryDelays[Math.Min(attempt, RetryDelays.Length - 1)], _stop.Token);
            }
            catch (OperationCanceledException)
            {
                return;
            }
        }

        _raise(new ToolCallResultNotDelivered(toolCallId, $"the server did not take the answer in {MaxAttempts} attempts"));
    }
}
