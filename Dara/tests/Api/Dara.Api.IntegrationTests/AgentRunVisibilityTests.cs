using Dara.Api.IntegrationTests.Hosting;
using Dara.Contracts.Groups.Routes;
using Dara.Contracts.Groups.Values;

namespace Dara.Api.IntegrationTests;

// a run is seen by its author, the owner of the group and the devices it could use; for the other members it does not exist
public class AgentRunVisibilityTests(AgentRunHost fixture) : IClassFixture<AgentRunHost>
{
    [Fact]
    public async Task ParticipantMayNotStopTheRunAndAnotherMemberDoesNotFindIt()
    {
        var team = await Team.CreateAsync(fixture.Host, "visibility");
        var lamp = await team.AddDeviceAsync(team.Friend, "Lamp");
        await using var lampOnline = await HubListener.ConnectAsync(lamp.Caller);
        // in the group, but without a tool the run could use
        var watch = await fixture.Host.RegisterDeviceAsync(team.Friend, "Watch");
        await team.JoinAsync(watch.Caller);
        var run = await team.PlanAsync("Lamp_Randomizer_FlipCoin {}", "answer: done");

        (await lamp.Caller.GetAsync(AgentRunRoutes.AgentRun(run.AgentRunId))).ShouldBe(200);
        (await lamp.Caller.PostAsync(AgentRunRoutes.Cancel(run.AgentRunId))).ShouldBe(403, "forbidden");

        (await watch.Caller.GetAsync(AgentRunRoutes.AgentRun(run.AgentRunId))).ShouldBe(404, "not_found");
        var hidden = await watch.Caller.PostAsync(AgentRunRoutes.Cancel(run.AgentRunId));
        hidden.ShouldBe(404, "not_found");
        Assert.Equal((await watch.Caller.PostAsync(AgentRunRoutes.Cancel(Guid.NewGuid()))).BodyWithoutTraceId(), hidden.BodyWithoutTraceId());
        Assert.DoesNotContain(run.AgentRunId.ToString(), (await watch.Caller.GetAsync(AgentRunRoutes.AgentRuns())).Body);

        Assert.Equal(AgentRunStatuses.AwaitingApproval, (await team.ReadRunAsync(run.AgentRunId)).Status);
        (await team.Author.Panel.PostAsync(AgentRunRoutes.Cancel(run.AgentRunId))).ShouldBe(204);
    }
}
