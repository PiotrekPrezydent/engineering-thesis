using Dara.BuildingBlocks.Infrastructure.Configuration;
using Dara.Modules.Groups.Application;
using Dara.Modules.Groups.Application.MemberToolCalls.InternalCommands.TimeOutToolCall;
using Dara.Modules.Groups.Application.MemberToolCalls.Queries.Dtos;
using Dara.Modules.Groups.Application.MemberToolCalls.Queries.GetOverdueToolCalls;
using Dara.Modules.Groups.Infrastructure.Workers;
using Microsoft.Extensions.Logging;

namespace Dara.Modules.Groups.Infrastructure.MemberToolCalls.Workers;

// ends the calls a device did not answer in time
internal class ToolCallTimeoutWorker : TimeoutWorker
{
    public ToolCallTimeoutWorker(IModuleCompositionRoot compositionRoot, ToolCallTimeoutOptions options, TimeProvider timeProvider,
        ILogger<ToolCallTimeoutWorker> logger) : base(compositionRoot, options.ResultTimeout, options.CheckInterval, timeProvider, logger)
    {
    }

    protected override async Task<IReadOnlyList<Guid>> FindOverdueAsync(IGroupsModule module, DateTime startedBefore)
    {
        var calls = await module.ExecuteQueryAsync<GetOverdueToolCallsQuery, List<OverdueToolCallDto>>(new GetOverdueToolCallsQuery(startedBefore));
        return calls.Select(c => c.ToolCallId).ToList();
    }

    protected override Task TimeOutAsync(IGroupsModule module, Guid id)
    {
        return module.ExecuteCommandAsync(new TimeOutToolCallCommand(id));
    }
}
