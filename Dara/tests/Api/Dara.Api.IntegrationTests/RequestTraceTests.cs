using System.Diagnostics;
using Dara.Api.IntegrationTests.Hosting;
using Dara.BuildingBlocks.Infrastructure.Configuration;
using Dara.BuildingBlocks.Infrastructure.Messaging.Inbox;
using Dara.BuildingBlocks.Infrastructure.Messaging.InternalCommands;
using Dara.BuildingBlocks.Infrastructure.Messaging.Outbox;
using Dara.Contracts.Groups.Requests;
using Dara.Contracts.Groups.Responses;
using Dara.Contracts.Groups.Routes;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Dara.Api.IntegrationTests;

// a problem found in one module leads to the request that caused it, whatever module took it
public class RequestTraceTests
{
    [Fact]
    public async Task EffectsOfARequestInOtherModulesHaveItsTraceId()
    {
        var ct = TestContext.Current.CancellationToken;
        await using var host = await TestHost.StartAsync(ct);
        var anna = await host.RegisterAccountAsync("anna");

        string traceId;
        // the client sends its trace with the request, as a browser or a proxy does
        using (var request = new Activity("request").Start())
        {
            traceId = request.TraceId.ToString();
            await anna.Panel.CreateAsync<CreateGroupResponse>(GroupRoutes.Groups, new CreateGroupRequest("home"));
        }

        await host.Modules.WaitForEmptyQueuesAsync(ct);

        Assert.Contains("outbox", await ReadQueuesWithTraceAsync(host.Modules.Groups, traceId));
        Assert.Contains("inbox", await ReadQueuesWithTraceAsync(host.Modules.Authorization, traceId));
        // the account came with another request
        Assert.Empty(await ReadQueuesWithTraceAsync(host.Modules.Identity, traceId));
    }

    private static async Task<List<string>> ReadQueuesWithTraceAsync(IModuleCompositionRoot module, string traceId)
    {
        await using var scope = module.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<DbContext>();
        var messages = new[]
        {
            (Queue: "outbox", Traces: await context.Set<OutboxMessage>().Select(m => m.TraceParent).ToListAsync()),
            (Queue: "inbox", Traces: await context.Set<InboxMessage>().Select(m => m.TraceParent).ToListAsync()),
            (Queue: "internal commands", Traces: await context.Set<InternalCommand>().Select(m => m.TraceParent).ToListAsync())
        };
        return messages.Where(m => m.Traces.Any(t => t?.Contains(traceId) == true)).Select(m => m.Queue).ToList();
    }
}
