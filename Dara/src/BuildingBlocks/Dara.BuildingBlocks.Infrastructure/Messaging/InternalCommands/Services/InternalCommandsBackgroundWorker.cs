using Dara.BuildingBlocks.Infrastructure.Configuration;
using Dara.BuildingBlocks.Infrastructure.Configuration.Messaging;
using Dara.BuildingBlocks.Infrastructure.Messaging.InternalCommands.Persistence;
using Dara.BuildingBlocks.Infrastructure.Messaging.InternalCommands.Selection;
using Dara.BuildingBlocks.Infrastructure.Messaging.Queue;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Dara.BuildingBlocks.Infrastructure.Messaging.InternalCommands.Services;

// one per module: runs up to InternalCommandsParallelism commands at once, each in its own scope, so a long command
// takes one slot and holds back neither the other commands nor the outbox and the inbox of the module
public class InternalCommandsBackgroundWorker : BackgroundService
{
    private readonly IModuleCompositionRoot _compositionRoot;
    private readonly QueueSignal<InternalCommand> _signal;
    private readonly ModuleMessagingOptions _options;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<InternalCommandsBackgroundWorker> _logger;
    private readonly UnrecordedFailures _unrecorded;

    // touched only by the loop; a finished command only signals the loop
    private readonly Dictionary<Guid, (RunningInternalCommand Command, Task Task)> _running = new();

    public InternalCommandsBackgroundWorker(IModuleCompositionRoot compositionRoot, QueueSignal<InternalCommand> signal, ModuleMessagingOptions options, TimeProvider timeProvider, ILogger<InternalCommandsBackgroundWorker> logger)
    {
        if (options.InternalCommandsParallelism < 1)
            throw new ArgumentOutOfRangeException(nameof(options), "InternalCommandsParallelism must be at least 1.");
        if (options.InternalCommandsLookahead < 1)
            throw new ArgumentOutOfRangeException(nameof(options), "InternalCommandsLookahead must be at least 1.");

        _compositionRoot = compositionRoot;
        _signal = signal;
        _options = options;
        _timeProvider = timeProvider;
        _logger = logger;
        _unrecorded = new UnrecordedFailures(options.Retry);
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("Internal commands worker started");

        try
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                var sleep = _options.IdleTimeout;

                try
                {
                    sleep = await StartReadyCommandsAsync(stoppingToken);
                }
                catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
                {
                    _logger.LogError(ex, "Error reading internal commands");
                    sleep = Min(TimeSpan.FromSeconds(1), _options.IdleTimeout);
                }

                await _signal.WaitAsync(sleep, stoppingToken);
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
        }

        // no new commands after the stop; the running ones finish, an unfinished one has no ProcessedDate and returns
        await Task.WhenAll(_running.Values.Select(r => r.Task));
    }

    // starts the ready commands and returns how long the loop may sleep without a signal
    private async Task<TimeSpan> StartReadyCommandsAsync(CancellationToken stoppingToken)
    {
        foreach (var finished in _running.Where(r => r.Value.Task.IsCompleted).Select(r => r.Key).ToList())
            _running.Remove(finished);

        var freeSlots = _options.InternalCommandsParallelism - _running.Count;
        if (freeSlots <= 0)
            return _options.IdleTimeout;

        var now = _timeProvider.GetUtcNow().UtcDateTime;
        var selection = await SelectReadyCommandsAsync(freeSlots, now, stoppingToken);

        foreach (var command in selection.Ready)
        {
            var running = new RunningInternalCommand(command.Id, command.OrderingKey, command.ConcurrencyGroup);
            var task = Task.Run(() => RunCommandAsync(command.Id, stoppingToken), CancellationToken.None);
            _running.Add(command.Id, (running, task));

            // only after the task has completed: a loop woken earlier would still count its slot as taken and sleep again
            _ = task.ContinueWith(_ => _signal.Notify(), CancellationToken.None, TaskContinuationOptions.None, TaskScheduler.Default);
        }

        if (selection.NextAttemptAt == null)
            return _options.IdleTimeout;

        return Min(selection.NextAttemptAt.Value - now, _options.IdleTimeout);
    }

    // commands that wait for a retry, for their key or for their group could fill every read of a fixed size and hold back
    // the ready ones behind them, so a read that leaves a slot free is made again with more commands
    private async Task<InternalCommandSelection> SelectReadyCommandsAsync(int freeSlots, DateTime now, CancellationToken stoppingToken)
    {
        await using var scope = _compositionRoot.CreateAsyncScope();
        var repository = scope.ServiceProvider.GetRequiredService<IInternalCommandRepository>();
        var running = _running.Values.Select(r => r.Command).ToList();

        for (var count = _options.InternalCommandsLookahead; ; count *= 4)
        {
            var pending = await repository.GetPendingCommandsAsync(count, stoppingToken);
            var selection = InternalCommandSelector.Select(pending.Select(WithUnrecordedFailure).ToList(), running, now, freeSlots,
                _options.ConcurrencyLimits);
            if (selection.Ready.Count == freeSlots || pending.Count < count)
                return selection;
        }
    }

    // the command still waits in its place, so it holds its ordering key like after a recorded failure
    private PendingInternalCommand WithUnrecordedFailure(PendingInternalCommand command)
    {
        return _unrecorded.FindNextAttemptAt(command.Id) is { } nextAttemptAt ? command with { NextAttemptAt = nextAttemptAt } : command;
    }

    private async Task RunCommandAsync(Guid commandId, CancellationToken stoppingToken)
    {
        try
        {
            await using var scope = _compositionRoot.CreateAsyncScope();
            var processor = scope.ServiceProvider.GetRequiredService<IInternalCommandProcessor>();
            await processor.ProcessAsync(commandId, stoppingToken);
            _unrecorded.Remove(commandId);
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // the host stops; the command was not executed and returns at the next start
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Internal command {CommandId} failed", commandId);
            await RecordFailureAsync(commandId, ex);
        }
    }

    // a new scope, so nothing tracked by the failed attempt (for example a command it queued) is saved with the error
    private async Task RecordFailureAsync(Guid commandId, Exception error)
    {
        try
        {
            await using var scope = _compositionRoot.CreateAsyncScope();
            var processor = scope.ServiceProvider.GetRequiredService<IInternalCommandProcessor>();
            await processor.RecordFailureAsync(commandId, error, CancellationToken.None);
            _unrecorded.Remove(commandId);
        }
        catch (Exception ex)
        {
            _unrecorded.Add(commandId, _timeProvider.GetUtcNow().UtcDateTime);
            _logger.LogError(ex, "Could not record the failure of internal command {CommandId}", commandId);
        }
    }

    private static TimeSpan Min(TimeSpan a, TimeSpan b) => a < b ? a : b;
}
