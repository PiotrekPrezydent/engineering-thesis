using Dara.BuildingBlocks.Infrastructure.Configuration;
using Dara.Modules.Groups.Application;
using Dara.Modules.Groups.Application.MemberToolCalls.Commands.TimeOutToolCall;
using Dara.Modules.Groups.Application.MemberToolCalls.Queries.Dtos;
using Dara.Modules.Groups.Application.MemberToolCalls.Queries.GetOverdueToolCalls;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Dara.Modules.Groups.Infrastructure.MemberToolCalls.Workers;

// ends the calls a device did not answer in time; every call in its own scope and transaction, a failed one waits for the next
// check
public class ToolCallTimeoutWorker : BackgroundService
{
    private readonly IModuleCompositionRoot _compositionRoot;
    private readonly ToolCallTimeoutOptions _options;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<ToolCallTimeoutWorker> _logger;

    public ToolCallTimeoutWorker(IModuleCompositionRoot compositionRoot, ToolCallTimeoutOptions options, TimeProvider timeProvider,
        ILogger<ToolCallTimeoutWorker> logger)
    {
        _compositionRoot = compositionRoot;
        _options = options;
        _timeProvider = timeProvider;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                try
                {
                    await TimeOutOverdueCallsAsync(stoppingToken);
                }
                catch (Exception exception) when (!stoppingToken.IsCancellationRequested)
                {
                    _logger.LogError(exception, "Error checking overdue tool calls");
                }

                await Task.Delay(_options.CheckInterval, _timeProvider, stoppingToken);
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
        }
    }

    // a batch at a time, the next check takes the rest
    private async Task TimeOutOverdueCallsAsync(CancellationToken stoppingToken)
    {
        List<OverdueToolCallDto> overdue;
        await using (var scope = _compositionRoot.CreateAsyncScope())
        {
            var module = scope.ServiceProvider.GetRequiredService<IGroupsModule>();
            var createdBefore = _timeProvider.GetUtcNow().UtcDateTime - _options.ResultTimeout;
            overdue = await module.ExecuteQueryAsync<GetOverdueToolCallsQuery, List<OverdueToolCallDto>>(new GetOverdueToolCallsQuery(createdBefore));
        }

        foreach (var call in overdue)
        {
            if (stoppingToken.IsCancellationRequested)
                return;

            try
            {
                await using var scope = _compositionRoot.CreateAsyncScope();
                var module = scope.ServiceProvider.GetRequiredService<IGroupsModule>();
                await module.ExecuteCommandAsync(new TimeOutToolCallCommand(call.ToolCallId));
            }
            catch (Exception exception) when (!stoppingToken.IsCancellationRequested)
            {
                _logger.LogWarning(exception, "Tool call {ToolCallId} was not timed out, the next check tries again", call.ToolCallId);
            }
        }
    }
}
