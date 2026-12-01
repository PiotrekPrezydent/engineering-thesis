using System.Net;
using Dara.Clients.Core.Api;
using Dara.Clients.Core.Events;
using Dara.Clients.Core.Plugins;
using Dara.Shared.Contracts.Orchestration;
using Microsoft.Extensions.Logging;

namespace Dara.Clients.Core.Steps;

// a step of a plan on this client (ADR-0030 point 8): the answer goes at once and reads only the map of functions in
// memory (TASK-ENG-046-A3, no I/O before the ack); the function runs in the background and its result goes over http
// with the step id, again after a failure of the network or the server. A step id seen before is accepted without a
// second run (TASK-ENG-046-A4); results do not outlive a restart of the client
internal sealed class StepExecutor : IAsyncDisposable
{
    private const int SeenLimit = 1000;
    private static readonly TimeSpan[] RetryDelays =
        [TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(10), TimeSpan.FromSeconds(30)];
    private const int MaxAttempts = 20;

    private readonly PluginRuntime _plugins;
    private readonly DaraApiClient _api;
    private readonly Action<DaraClientEvent> _raise;
    private readonly ILogger _logger;
    private readonly CancellationTokenSource _stop = new();
    private readonly HashSet<Guid> _seen = [];
    private readonly Queue<Guid> _seenOrder = new();
    private readonly HashSet<Task> _running = [];

    public StepExecutor(PluginRuntime plugins, DaraApiClient api, Action<DaraClientEvent> raise, ILogger<StepExecutor> logger)
    {
        _plugins = plugins;
        _api = api;
        _raise = raise;
        _logger = logger;
    }

    public ExecuteStepAck Accept(ExecuteStepRequest request)
    {
        LoadedFunction? function;
        lock (_seen)
        {
            if (_seen.Contains(request.StepId))
                return new ExecuteStepAck(request.StepId, true, null);

            function = _plugins.FindFunction(request.FunctionId);
            var refusal = function is null
                ? $"{request.FunctionName} is not available on this client (switched off, removed or unknown)"
                : function.FunctionName != request.FunctionName
                    ? $"the function {request.FunctionId} is {function.FunctionName} on this client, not {request.FunctionName}"
                    : null;
            if (refusal != null)
            {
                _raise(new StepRejected(request.StepId, request.FunctionName, refusal));
                return new ExecuteStepAck(request.StepId, false, refusal);
            }

            _seen.Add(request.StepId);
            _seenOrder.Enqueue(request.StepId);
            if (_seenOrder.Count > SeenLimit)
                _seen.Remove(_seenOrder.Dequeue());
        }

        var run = Task.Run(() => RunAsync(request, function!), CancellationToken.None);
        lock (_running)
            _running.Add(run);
        run.ContinueWith(t =>
        {
            lock (_running)
                _running.Remove(t);
        }, TaskScheduler.Default);

        return new ExecuteStepAck(request.StepId, true, null);
    }

    // waits for the functions and the results that are on their way (tests, a clean stop)
    public async Task WhenIdleAsync(CancellationToken cancellationToken = default)
    {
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
            _logger.LogWarning("Functions of steps still run while the client stops");
        }

        _stop.Dispose();
    }

    private async Task RunAsync(ExecuteStepRequest request, LoadedFunction function)
    {
        _raise(new StepStarted(request.StepId, function.FunctionName));
        _logger.LogInformation("Step {StepId}: {Function} starts", request.StepId, function.FunctionName);

        FunctionOutcome outcome;
        try
        {
            var arguments = ArgumentBinder.Bind(function.Method, request.Arguments, function.Bindings, function.Variables, _stop.Token);
            outcome = await FunctionInvoker.InvokeAsync(function.Type, function.Method, arguments);
        }
        catch (ArgumentBindingException e)
        {
            outcome = new FunctionOutcome(false, null, e.Message);
        }

        var result = Limit(outcome);
        _raise(new StepEnded(request.StepId, function.FunctionName, result.Succeeded, result.Result?.GetRawText(), result.Error));
        await SendAsync(request.StepId, result);
    }

    // the server takes at most StepResultLimits: a longer error is cut, a longer result is a failure
    private static StepResultRequest Limit(FunctionOutcome outcome)
    {
        if (outcome.Succeeded)
        {
            var length = outcome.Result?.GetRawText().Length ?? 0;
            return length <= StepResultLimits.MaxResultJsonLength
                ? new StepResultRequest(true, outcome.Result, null)
                : new StepResultRequest(false, null, $"the result has {length} characters of json, more than {StepResultLimits.MaxResultJsonLength}");
        }

        var error = string.IsNullOrWhiteSpace(outcome.Error) ? "the function failed" : outcome.Error;
        return new StepResultRequest(false, null, error.Length > StepResultLimits.MaxErrorLength ? error[..StepResultLimits.MaxErrorLength] : error);
    }

    private async Task SendAsync(Guid stepId, StepResultRequest result)
    {
        for (var attempt = 0; attempt < MaxAttempts; attempt++)
        {
            try
            {
                await _api.SubmitStepResultAsync(stepId, result, _stop.Token);
                return;
            }
            catch (DaraApiException e) when ((int)e.StatusCode < 500)
            {
                // 404 a step of another client or unknown, 409 a step that ended (a timeout, a cancel, a second result)
                _logger.LogWarning("The result of step {StepId} was refused: {Message}", stepId, e.Message);
                _raise(new StepResultNotDelivered(stepId, e.StatusCode == HttpStatusCode.Conflict ? $"the step takes no result any more: {e.Message}" : e.Message));
                return;
            }
            catch (Exception e) when (e is DaraApiException or HttpRequestException or TaskCanceledException && !_stop.IsCancellationRequested)
            {
                _logger.LogWarning("The result of step {StepId} could not be sent ({Message}), trying again", stepId, e.Message);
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

        _raise(new StepResultNotDelivered(stepId, $"the server did not take the result in {MaxAttempts} attempts"));
    }
}
