using Dara.BuildingBlocks.Infrastructure.Configuration;
using Dara.Modules.Groups.Application;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Dara.Modules.Groups.Infrastructure.Workers;

// ends what waits longer than the limit; each one in its own scope and transaction, a failed one waits for the next check
internal abstract class TimeoutWorker : BackgroundService
{
    private readonly IModuleCompositionRoot _compositionRoot;
    private readonly TimeSpan _limit;
    private readonly TimeSpan _checkInterval;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger _logger;

    protected TimeoutWorker(IModuleCompositionRoot compositionRoot, TimeSpan limit, TimeSpan checkInterval, TimeProvider timeProvider,
        ILogger logger)
    {
        _compositionRoot = compositionRoot;
        _limit = limit;
        _checkInterval = checkInterval;
        _timeProvider = timeProvider;
        _logger = logger;
    }

    // a batch at a time, the next check takes the rest
    protected abstract Task<IReadOnlyList<Guid>> FindOverdueAsync(IGroupsModule module, DateTime startedBefore);

    protected abstract Task TimeOutAsync(IGroupsModule module, Guid id);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                try
                {
                    await TimeOutOverdueAsync(stoppingToken);
                }
                catch (Exception exception) when (!stoppingToken.IsCancellationRequested)
                {
                    _logger.LogError(exception, "Error checking what is overdue");
                }

                await Task.Delay(_checkInterval, _timeProvider, stoppingToken);
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
        }
    }

    private async Task TimeOutOverdueAsync(CancellationToken stoppingToken)
    {
        IReadOnlyList<Guid> overdue;
        await using (var scope = _compositionRoot.CreateAsyncScope())
        {
            var startedBefore = _timeProvider.GetUtcNow().UtcDateTime - _limit;
            overdue = await FindOverdueAsync(scope.ServiceProvider.GetRequiredService<IGroupsModule>(), startedBefore);
        }

        foreach (var id in overdue)
        {
            if (stoppingToken.IsCancellationRequested)
                return;

            try
            {
                await using var scope = _compositionRoot.CreateAsyncScope();
                await TimeOutAsync(scope.ServiceProvider.GetRequiredService<IGroupsModule>(), id);
            }
            catch (Exception exception) when (!stoppingToken.IsCancellationRequested)
            {
                _logger.LogWarning(exception, "{OverdueId} was not timed out, the next check tries again", id);
            }
        }
    }
}
