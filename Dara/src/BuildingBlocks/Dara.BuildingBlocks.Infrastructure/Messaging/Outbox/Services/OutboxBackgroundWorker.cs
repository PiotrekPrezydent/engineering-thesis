using Dara.BuildingBlocks.Infrastructure.Configuration;
using Dara.BuildingBlocks.Infrastructure.Configuration.Messaging;
using Dara.BuildingBlocks.Infrastructure.Messaging.Outbox.Persistence;
using Dara.BuildingBlocks.Infrastructure.Messaging.Queue;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Dara.BuildingBlocks.Infrastructure.Messaging.Outbox.Services;

// processes the ready outbox messages one by one, each in its own scope; a failed message gets Attempts, LastError and
// NextAttemptAt in a new scope and waits for its retry (or is parked when no retry can help), while the later messages go on
public class OutboxBackgroundWorker : BackgroundService
{
    private readonly QueueSignal<OutboxMessage> _signal;
    private readonly IModuleCompositionRoot _compositionRoot;
    private readonly ModuleMessagingConfiguration _options;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<OutboxBackgroundWorker> _logger;
    private readonly UnrecordedFailures _unrecorded;

    private int _outboxWorkerLoops = 0;
    private int _outboxProcessorCalls = 0;
    private int _outboxTimeoutCount = 0;

    public OutboxBackgroundWorker(QueueSignal<OutboxMessage> signal, IModuleCompositionRoot compositionRoot, ModuleMessagingConfiguration options, TimeProvider timeProvider, ILogger<OutboxBackgroundWorker> logger)
    {
        _signal = signal;
        _compositionRoot = compositionRoot;
        _options = options;
        _timeProvider = timeProvider;
        _logger = logger;
        _unrecorded = new UnrecordedFailures(options.Retry);
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("Outbox worker started");

        try
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                _outboxWorkerLoops++;
                TimeSpan sleep;

                try
                {
                    sleep = await ProcessReadyMessagesAsync(stoppingToken);
                }
                catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
                {
                    _logger.LogError(ex, "Error processing outbox");
                    sleep = Min(TimeSpan.FromSeconds(1), _options.IdleTimeout);
                }

                await WaitAsync(sleep, stoppingToken);
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
        }
    }

    // processes one batch and returns how long the loop may sleep without a signal
    private async Task<TimeSpan> ProcessReadyMessagesAsync(CancellationToken stoppingToken)
    {
        var now = _timeProvider.GetUtcNow().UtcDateTime;
        IReadOnlyList<Guid> pendingIds;
        await using (var fetchScope = _compositionRoot.CreateAsyncScope())
        {
            var repository = fetchScope.ServiceProvider.GetRequiredService<IOutboxRepository>();
            pendingIds = await repository.GetPendingMessagesAsync(_options.BatchSize, now, _unrecorded.GetWaiting(now).Keys.ToList(), stoppingToken);
        }

        foreach (var messageId in pendingIds)
        {
            stoppingToken.ThrowIfCancellationRequested();
            await ProcessMessageAsync(messageId, stoppingToken);
        }

        // a full batch: more messages may be ready
        if (pendingIds.Count >= _options.BatchSize)
            return TimeSpan.Zero;

        now = _timeProvider.GetUtcNow().UtcDateTime;
        var waiting = _unrecorded.GetWaiting(now);
        DateTime? nextAttemptAt;
        await using (var fetchScope = _compositionRoot.CreateAsyncScope())
        {
            var repository = fetchScope.ServiceProvider.GetRequiredService<IOutboxRepository>();
            nextAttemptAt = await repository.GetNextAttemptAtAsync(waiting.Keys.ToList(), stoppingToken);
        }

        foreach (var attemptAt in waiting.Values)
            nextAttemptAt = nextAttemptAt < attemptAt ? nextAttemptAt : attemptAt;

        if (nextAttemptAt == null)
            return _options.IdleTimeout;

        return Min(nextAttemptAt.Value - now, _options.IdleTimeout);
    }

    private async Task ProcessMessageAsync(Guid messageId, CancellationToken stoppingToken)
    {
        try
        {
            _outboxProcessorCalls++;
            await using var messageScope = _compositionRoot.CreateAsyncScope();
            var messageProcessor = messageScope.ServiceProvider.GetRequiredService<IOutboxMessageProcessor>();
            await messageProcessor.ProcessSingleMessageAsync(messageId, stoppingToken);
            _unrecorded.Remove(messageId);
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to process message {MessageId}.", messageId);
            await RecordFailureAsync(messageId, ex);
        }
    }

    // a new scope, so nothing tracked by the failed attempt (for example a command it queued) is saved with the error
    private async Task RecordFailureAsync(Guid messageId, Exception error)
    {
        try
        {
            await using var failureScope = _compositionRoot.CreateAsyncScope();
            var messageProcessor = failureScope.ServiceProvider.GetRequiredService<IOutboxMessageProcessor>();
            await messageProcessor.RecordFailureAsync(messageId, error, CancellationToken.None);
            _unrecorded.Remove(messageId);
        }
        catch (Exception ex)
        {
            _unrecorded.Add(messageId, _timeProvider.GetUtcNow().UtcDateTime);
            _logger.LogError(ex, "Could not record the failure of message {MessageId}", messageId);
        }
    }

    private async Task WaitAsync(TimeSpan sleep, CancellationToken stoppingToken)
    {
        if (sleep <= TimeSpan.Zero)
            return;

        using var timeoutCts = new CancellationTokenSource(sleep, _timeProvider);
        using var linkedCts = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken, timeoutCts.Token);

        try
        {
            await _signal.WaitAsync(linkedCts.Token);
        }
        catch (OperationCanceledException) when (!stoppingToken.IsCancellationRequested)
        {
            _outboxTimeoutCount++;
        }
    }

    private static TimeSpan Min(TimeSpan a, TimeSpan b) => a < b ? a : b;

    public override void Dispose()
    {
        _logger.LogDebug("Outbox worker stopped after {Loops} loops, {ProcessorCalls} processor calls and {Timeouts} timeouts",
            _outboxWorkerLoops, _outboxProcessorCalls, _outboxTimeoutCount);
        base.Dispose();
    }
}
