using System.Net;
using Dara.Clients.Sdk.Api;
using Dara.Clients.Sdk.Api.Http;
using Dara.Clients.Sdk.Common;
using Dara.Clients.Sdk.Events;
using Dara.Clients.Sdk.Events.ToolCalls;
using Dara.Clients.Sdk.Plugins.Execution;
using Dara.Clients.Sdk.Plugins.Runtime;
using Dara.Contracts.Groups.Requests;
using Dara.Contracts.Groups.Responses;
using Microsoft.Extensions.Logging;

namespace Dara.Clients.Sdk.ToolCalls;

// the tool calls of this client over http: a signal of the hub and a new connection read the waiting calls. A call whose
// plugin is still synchronized, or is to be tried again after a failure, stays on the server and the calls are read again
// when that plugin is ready, so it holds no other call and one that ended meanwhile never runs. A call of a method the
// manifest does not give (unknown, disabled, removed) is rejected, any other runs in the executor of its installation in
// the background and the sender sends its result. One reading runs at a time; a request during one asks for exactly one
// more, and a reading that failed is tried again after a pause, because nothing else may ask for it while the connection
// holds. The server gives a call until it has the answer, so a call seen before (the last 1000) is skipped, and the journal
// on the disk marks a call before its method starts: a call that a killed or stopped client left behind is answered as
// interrupted, never run again, because its method may have done its work already. A call the server withdraws is
// cancelled like one over its time; when it did not start yet, it never starts. The end of the session interrupts the
// calls like a stop of the client
internal sealed class ToolCallRunner : IAsyncDisposable
{
    private const int SeenLimit = 1000;

    private const string Interrupted = "the client stopped while the method ran: it may have done its work, the result is lost and the call was not run again";

    // a method that ignores its cancel gets this much longer, then the call fails without it
    private static readonly TimeSpan CancelGrace = TimeSpan.FromSeconds(5);

    private readonly PluginRuntime _plugins;
    private readonly DaraApi _api;
    private readonly ToolCallResultSender _sender;
    private readonly ToolCallJournal _journal;
    private readonly TimeSpan _timeout;
    private readonly Action<DaraClientEvent> _raise;
    private readonly ILogger _logger;
    private readonly CancellationTokenSource _stop = new();
    private readonly CoalescingWork _fetch;
    private readonly RetryTimer _retry;
    private readonly HashSet<Guid> _seen = [];
    private readonly Queue<Guid> _seenOrder = new();
    // the calls that run a method, under the lock of _seen: a withdrawn call either is here or is only marked as seen
    private readonly Dictionary<Guid, RunningCall> _calls = [];
    // the calls the end of a session interrupted since the last reading, under the lock of _seen
    private readonly HashSet<Guid> _interrupted = [];
    // how many sessions ended, under the lock of _seen: a reading of a session that is over starts no call
    private int _endedSessions;
    private readonly HashSet<Task> _running = [];
    // the installations whose calls wait for their plugin
    private readonly HashSet<Guid> _awaited = [];
    // the calls a client before this one left in the journal; only the reading of the calls touches it
    private HashSet<Guid>? _leftBehind;

    // timeout is how long a method may run
    public ToolCallRunner(PluginRuntime plugins, DaraApi api, ToolCallJournal journal, TimeSpan timeout, Action<DaraClientEvent> raise,
        TimeProvider timeProvider, ILogger<ToolCallRunner> logger)
    {
        _plugins = plugins;
        _api = api;
        _journal = journal;
        _timeout = timeout;
        _raise = raise;
        _logger = logger;
        _sender = new ToolCallResultSender(api, raise, logger, _stop.Token);
        _fetch = new CoalescingWork(FetchAsync, OnFetchFailed, _stop.Token);
        _retry = new RetryTimer(_fetch.Request, timeProvider);
    }

    public void RequestFetch()
    {
        _fetch.Request();
    }

    // the server takes no answer to this call any more. One that did not come yet counts as seen, because a reading on its
    // way may still bring it; one that ended needs nothing
    public void Withdraw(Guid toolCallId)
    {
        lock (_seen)
        {
            if (_calls.TryGetValue(toolCallId, out var call))
                call.Withdrawal.Cancel();
            else
                MarkSeen(toolCallId);
        }
    }

    // the session is over: the methods get a cancel, and the next session of this client answers their calls as interrupted
    public void InterruptAll()
    {
        _retry.Stop();
        lock (_seen)
        {
            _endedSessions++;
            foreach (var (toolCallId, call) in _calls)
            {
                call.IsInterrupted = true;
                call.Withdrawal.Cancel();
                _interrupted.Add(toolCallId);
                _seen.Remove(toolCallId);
            }

            _calls.Clear();
        }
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
            if (running.Length > 0)
                await Task.WhenAll(running).WaitAsync(cancellationToken);
            else if (_fetch.IsIdle)
                return;

            // a plugin that is ready now asked for its calls
            await _fetch.WhenIdleAsync(cancellationToken);
        }
    }

    public async ValueTask DisposeAsync()
    {
        await _stop.CancelAsync();
        await _retry.DisposeAsync();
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

    private void OnFetchFailed(Exception e)
    {
        // without a session the next connection reads the calls anyway
        if (e is DaraApiException { StatusCode: HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden })
        {
            _retry.Stop();
            _logger.LogWarning("The tool calls could not be read: {Message}", e.Message);
            return;
        }

        var pause = _retry.Start(e);
        _logger.LogWarning("The tool calls could not be read, the next try is in {Pause}: {Message}", pause, e.Message);
    }

    private async Task FetchAsync(CancellationToken cancellationToken)
    {
        // the manifest says which plugins the calls below have to wait for
        await _plugins.WhenManifestReadAsync(cancellationToken);
        int endedSessions;
        lock (_seen)
            endedSessions = _endedSessions;
        var calls = (await _api.ToolCalls.GetAssignedAsync(cancellationToken)).Items;
        _leftBehind ??= _journal.Read();
        lock (_seen)
        {
            _leftBehind.UnionWith(_interrupted);
            _interrupted.Clear();
        }

        // a call the server gives no more ended without this client (a timeout, a cancel)
        var given = calls.Select(c => c.ToolCallId).ToHashSet();
        foreach (var ended in _leftBehind.Except(given).ToList())
        {
            _journal.Remove(ended);
            _leftBehind.Remove(ended);
        }

        // the same for a call that still runs: the signal of its end was lost with the connection
        foreach (var ended in RunningCalls().Except(given))
            Withdraw(ended);

        foreach (var call in calls)
        {
            // an interrupted call does not run, so it needs no plugin
            var leftBehind = _leftBehind.Contains(call.ToolCallId);
            if (!leftBehind && !IsReady(call.InstallationId))
                continue;

            // the next session reads the calls again
            if (!Accept(call, leftBehind, endedSessions))
                return;

            _leftBehind.Remove(call.ToolCallId);
        }

        _retry.Stop();
    }

    private List<Guid> RunningCalls()
    {
        lock (_seen)
            return _calls.Keys.ToList();
    }

    // a plugin that is not ready gets one wait, however many calls it has; after it the calls are read again
    private bool IsReady(Guid installationId)
    {
        lock (_awaited)
        {
            if (_awaited.Contains(installationId))
                return false;

            var settled = _plugins.WhenSettledAsync(installationId, _stop.Token);
            if (settled.IsCompletedSuccessfully)
                return true;

            _awaited.Add(installationId);
            Track(FetchAfterAsync(settled, installationId));
            return false;
        }
    }

    private async Task FetchAfterAsync(Task settled, Guid installationId)
    {
        await settled.ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
        lock (_awaited)
            _awaited.Remove(installationId);
        _fetch.Request();
    }

    // false when the session of the reading ended meanwhile
    private bool Accept(AssignedToolCallResponse call, bool leftBehind, int endedSessions)
    {
        var function = leftBehind ? null : _plugins.FindFunction(call.InstallationId, call.MethodKey);
        var running = function is null ? null : new RunningCall();
        lock (_seen)
        {
            if (endedSessions != _endedSessions)
                return false;

            if (!MarkSeen(call.ToolCallId))
                return true;

            if (running is not null)
                _calls.Add(call.ToolCallId, running);
        }

        if (leftBehind)
        {
            Track(FailInterruptedAsync(call));
            return true;
        }

        if (function is null || running is null)
        {
            var reason = $"{call.MethodKey} is not available on this client (disabled, removed or unknown)";
            _raise(new ToolCallRejected(call.ToolCallId, call.MethodKey, reason));
            Track(_sender.RejectAsync(call.ToolCallId, reason));
            return true;
        }

        Track(Task.Run(() => RunAndForgetAsync(call, function, running), CancellationToken.None));
        return true;
    }

    // false for a call seen before; under the lock of _seen
    private bool MarkSeen(Guid toolCallId)
    {
        if (!_seen.Add(toolCallId))
            return false;

        _seenOrder.Enqueue(toolCallId);
        if (_seenOrder.Count > SeenLimit)
            _seen.Remove(_seenOrder.Dequeue());
        return true;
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

    private async Task FailInterruptedAsync(AssignedToolCallResponse call)
    {
        _logger.LogWarning("Tool call {ToolCallId}: {Method} was interrupted by a stop of the client", call.ToolCallId, call.MethodKey);
        _raise(new ToolCallEnded(call.ToolCallId, call.MethodKey, false, null, Interrupted));
        if (await _sender.ReportAsync(call.ToolCallId, new ReportToolCallResultRequest(false, null, Interrupted)))
            _journal.Remove(call.ToolCallId);
    }

    private async Task RunAndForgetAsync(AssignedToolCallResponse call, LoadedFunction function, RunningCall running)
    {
        await RunAsync(call, function, running);
        lock (_seen)
        {
            // an interrupted call is out already, and its id may belong to a call of the next session
            if (!running.IsInterrupted)
                _calls.Remove(call.ToolCallId);
        }

        running.Withdrawal.Dispose();
    }

    // never throws: a stop of the client or the end of the session ends the call without an answer, the next start or
    // session answers it from the journal
    private async Task RunAsync(AssignedToolCallResponse call, LoadedFunction function, RunningCall running)
    {
        var withdrawn = running.Withdrawal.Token;
        try
        {
            _journal.Add(call.ToolCallId);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // without the mark a restart could run it twice
            var reason = $"the client could not note the start of the call, so it did not run it: {e.Message}";
            _logger.LogError("Tool call {ToolCallId}: {Reason}", call.ToolCallId, reason);
            _raise(new ToolCallEnded(call.ToolCallId, function.MethodKey, false, null, reason));
            await _sender.ReportAsync(call.ToolCallId, ToolCallResultSender.Limit(new FunctionOutcome(false, null, reason)));
            return;
        }

        _raise(new ToolCallStarted(call.ToolCallId, call.AgentRunId, function.MethodKey));
        _logger.LogInformation("Tool call {ToolCallId}: {Method} starts", call.ToolCallId, function.MethodKey);

        FunctionOutcome outcome;
        try
        {
            outcome = await InvokeAsync(call, function, withdrawn);
        }
        catch (OperationCanceledException) when (_stop.IsCancellationRequested)
        {
            _raise(new ToolCallInterrupted(call.ToolCallId, function.MethodKey));
            return;
        }
        catch (Exception e)
        {
            outcome = new FunctionOutcome(false, null, $"{e.GetType().Name}: {e.Message}");
        }

        if (running.IsInterrupted)
        {
            _logger.LogWarning("Tool call {ToolCallId}: {Method} was interrupted by the end of the session", call.ToolCallId, function.MethodKey);
            _raise(new ToolCallInterrupted(call.ToolCallId, function.MethodKey));
            return;
        }

        var result = ToolCallResultSender.Limit(outcome);
        _raise(new ToolCallEnded(call.ToolCallId, function.MethodKey, result.Succeeded, result.ResultJson, result.Error));
        // a withdrawn call has ended on the server, which refuses its answer
        var isAnswered = withdrawn.IsCancellationRequested || await _sender.ReportAsync(call.ToolCallId, result);
        if (isAnswered && !running.IsInterrupted)
            _journal.Remove(call.ToolCallId);
    }

    // the method gets a cancel at the limit or when the server withdraws the call; one that goes on anyway is left to
    // itself, so its call does not wait for it
    private async Task<FunctionOutcome> InvokeAsync(AssignedToolCallResponse call, LoadedFunction function, CancellationToken withdrawn)
    {
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(_stop.Token);
        limit.CancelAfter(_timeout);
        using var giveUp = CancellationTokenSource.CreateLinkedTokenSource(_stop.Token);
        giveUp.CancelAfter(_timeout + CancelGrace);
        // async, because the callbacks of a method must not hold the thread of the hub
        using var withdrawal = withdrawn.Register(() =>
        {
            giveUp.CancelAfter(CancelGrace);
            _ = limit.CancelAsync();
        });
        try
        {
            // withdrawn before the start
            limit.Token.ThrowIfCancellationRequested();
            var outcome = await function.Executor.InvokeAsync(new FunctionInvocation(call.ToolCallId, function.MethodKey, call.ArgumentsJson),
                limit.Token).WaitAsync(giveUp.Token);
            return !outcome.Succeeded && limit.IsCancellationRequested && !_stop.IsCancellationRequested ? Cancelled("was cancelled") : outcome;
        }
        catch (OperationCanceledException) when (!_stop.IsCancellationRequested)
        {
            return Cancelled(giveUp.IsCancellationRequested
                ? "does not react to its cancel: it may still do its work, the result is lost"
                : "was cancelled");
        }

        FunctionOutcome Cancelled(string end)
        {
            var reason = withdrawn.IsCancellationRequested
                ? "the method had its call withdrawn by the server"
                : $"the method did not end within {_timeout.TotalSeconds:0} s";
            return new FunctionOutcome(false, null, $"{reason} and {end}");
        }
    }

    // a call whose method runs: Withdrawal cancels it, an interrupted one gets no answer in this session
    private sealed class RunningCall
    {
        private volatile bool _isInterrupted;

        public CancellationTokenSource Withdrawal { get; } = new();
        public bool IsInterrupted { get => _isInterrupted; set => _isInterrupted = value; }
    }
}
