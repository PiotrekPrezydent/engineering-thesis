using Dara.BuildingBlocks.Application.Exceptions;
using Dara.Database.IntegrationTests.Hosting;
using Dara.Database.IntegrationTests.SqlServer;
using Dara.Modules.Groups.Domain.AgentOwners;
using Dara.Modules.Groups.Domain.AgentRuns;
using Dara.Modules.Groups.Domain.AgentRuns.ExecutionPlans;
using Dara.Modules.Groups.Domain.Groups;
using Dara.Modules.Groups.Domain.Members;
using Dara.Modules.Groups.Domain.MemberToolCalls;
using Microsoft.Extensions.DependencyInjection;
using static Dara.Testing.TestTime;

namespace Dara.Database.IntegrationTests.Groups;

// two requests that read the same state: the first save wins and the second one is refused, so no decision is taken on old data
public class GroupsParallelChangesTests(LocalDbInstance server)
{
    // a step of a cancelled run would still run on the phone of a member
    [Fact]
    public async Task CancelledRunRequestsNoStep()
    {
        await using var module = await SqlModule.CreateAsync(server, ModuleSchema.Groups);
        var home = await Home.SaveAsync(module);
        var saved = await home.SaveApprovedRunAsync(module, steps: 1);

        var refused = await module.RaceAsync(
            services => CancelAsync(services, saved.Id, home),
            services => RequestStepAsync(services, saved.Id));

        Assert.IsType<ConcurrencyConflictException>(refused);
        var run = await ReadRunAsync(module, saved.Id);
        Assert.Equal(AgentRunStatus.Cancelled, run.Status);
        Assert.Equal(PlanStepStatus.Cancelled, Assert.Single(run.Plan!.Steps).Status);
        Assert.Equal([["0"]], await module.Database.ReadAsync("SELECT COUNT(*) FROM MemberToolCalls"));
    }

    // the other order: the cancel has to see the requested step, it cancels its call too
    [Fact]
    public async Task RunWithAStepRequestedMeanwhileIsNotCancelledFromTheOldState()
    {
        await using var module = await SqlModule.CreateAsync(server, ModuleSchema.Groups);
        var home = await Home.SaveAsync(module);
        var saved = await home.SaveApprovedRunAsync(module, steps: 1);

        var refused = await module.RaceAsync(
            services => RequestStepAsync(services, saved.Id),
            services => CancelAsync(services, saved.Id, home));

        Assert.IsType<ConcurrencyConflictException>(refused);
        var run = await ReadRunAsync(module, saved.Id);
        Assert.Equal(saved.Status, run.Status);
        Assert.Equal(PlanStepStatus.Requested, Assert.Single(run.Plan!.Steps).Status);
    }

    [Fact]
    public async Task StepIsRequestedOnce()
    {
        await using var module = await SqlModule.CreateAsync(server, ModuleSchema.Groups);
        var home = await Home.SaveAsync(module);
        var saved = await home.SaveApprovedRunAsync(module, steps: 2);

        var refused = await module.RaceAsync(services => RequestStepAsync(services, saved.Id), services => RequestStepAsync(services, saved.Id));

        Assert.IsType<ConcurrencyConflictException>(refused);
        Assert.Equal([["1"]], await module.Database.ReadAsync("SELECT COUNT(*) FROM MemberToolCalls"));
    }

    [Fact]
    public async Task CallEndsOnceWithItsResultOrWithTheTimeOut()
    {
        await using var module = await SqlModule.CreateAsync(server, ModuleSchema.Groups);
        var home = await Home.SaveAsync(module);
        var run = await home.SaveApprovedRunAsync(module, steps: 1);
        var callId = run.Plan!.Steps[0].ToolCallId;
        await module.SaveAsync(services => RequestStepAsync(services, run.Id));

        var refused = await module.RaceAsync(
            async services => (await services.GetRequiredService<IMemberToolCallRepository>().GetByIdAsync(callId)).Complete(home.Phone.Id, [home.Phone.Id], "87", Now),
            async services => (await services.GetRequiredService<IMemberToolCallRepository>().GetByIdAsync(callId)).TimeOut(Now));

        Assert.IsType<ConcurrencyConflictException>(refused);
        var call = await module.ReadAsync(services => services.GetRequiredService<IMemberToolCallRepository>().GetByIdAsync(callId));
        Assert.Equal((MemberToolCallStatus.Completed, "87"), (call.Status, call.ResultJson));
    }

    // the members are one value of the group, the second save would drop the member of the first one
    [Fact]
    public async Task JoiningMemberDoesNotRemoveAnotherOneJoiningAtTheSameTime()
    {
        await using var module = await SqlModule.CreateAsync(server, ModuleSchema.Groups);
        var home = await Home.SaveAsync(module);
        var (tablet, laptop) = (Home.NewMember("Tablet"), Home.NewMember("Laptop"));
        await module.AddAsync(tablet, laptop);

        var refused = await module.RaceAsync(services => JoinAsync(services, tablet), services => JoinAsync(services, laptop));

        Assert.IsType<ConcurrencyConflictException>(refused);
        Assert.Equal([home.Phone.Id, tablet.Id], (await ReadGroupAsync()).MemberIds);

        // the refused one joins when it tries again
        await module.SaveAsync(services => JoinAsync(services, laptop));
        Assert.Equal([home.Phone.Id, tablet.Id, laptop.Id], (await ReadGroupAsync()).MemberIds);

        Task<Group> ReadGroupAsync() => module.ReadAsync(services => services.GetRequiredService<IGroupRepository>().GetByIdAsync(home.Group.Id));

        async Task JoinAsync(IServiceProvider services, Member member)
        {
            var group = await services.GetRequiredService<IGroupRepository>().GetByIdAsync(home.Group.Id);
            group.Join(member, group.JoinCode.Value, Now);
        }
    }

    // both change only rows below the account, so its own row has to notice them
    [Fact]
    public async Task ConfigurationDoesNotUseAKeyRemovedMeanwhile()
    {
        await using var module = await SqlModule.CreateAsync(server, ModuleSchema.Groups);
        var owner = AgentOwner.Create(new UserId(Guid.NewGuid()));
        var keyId = owner.AddApiKey(new ApiKeyId(Guid.NewGuid()), "Key", "openai", new EncryptedApiKey("cipher")).Id;
        await module.AddAsync(owner);

        var refused = await module.RaceAsync(
            async services => (await FindOwnerAsync(services)).RemoveApiKey(keyId),
            async services => (await FindOwnerAsync(services)).AddConfiguration("Agent", "openai", "gpt", keyId, null, null));

        Assert.IsType<ConcurrencyConflictException>(refused);
        var saved = await module.ReadAsync(FindOwnerAsync);
        Assert.Empty(saved.ApiKeys);
        Assert.Empty(saved.Configurations);

        async Task<AgentOwner> FindOwnerAsync(IServiceProvider services) =>
            (await services.GetRequiredService<IAgentOwnerRepository>().FindByIdAsync(owner.Id))!;
    }

    private static Task<AgentRun> ReadRunAsync(SqlModule module, AgentRunId runId) =>
        module.ReadAsync(services => services.GetRequiredService<IAgentRunRepository>().GetByIdAsync(runId));

    private static async Task CancelAsync(IServiceProvider services, AgentRunId runId, Home home)
    {
        var run = await services.GetRequiredService<IAgentRunRepository>().GetByIdAsync(runId);
        run.Cancel(home.Phone.Id, home.Phone.Id, Now);
    }

    private static async Task RequestStepAsync(IServiceProvider services, AgentRunId runId)
    {
        var run = await services.GetRequiredService<IAgentRunRepository>().GetByIdAsync(runId);
        var call = run.RequestStep(run.Plan!.NextStep!.ToolCallId, new Dictionary<MemberToolCallId, string>(), Now);
        await services.GetRequiredService<IMemberToolCallRepository>().AddAsync(call!);
    }
}
