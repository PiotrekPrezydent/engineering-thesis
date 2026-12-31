using Dara.Modules.Groups.Application.AgentRuns.Commands.CancelAgentRun;
using Dara.Modules.Groups.Application.AgentRuns.Commands.RejectExecutionPlan;
using Dara.Modules.Groups.Application.GroupMessages.Queries.Dtos;
using Dara.Modules.Groups.Application.MemberToolCalls.Commands.ReportToolCallResult;
using Dara.Modules.Groups.Domain.GroupMessages;
using Dara.Modules.Groups.Infrastructure.MemberToolCalls.Workers;
using Dara.Testing;
using static Dara.Modules.Groups.IntegrationTests.Fakes.ScriptedPlanningChatClient;

namespace Dara.Modules.Groups.IntegrationTests;

// what the agent channel tells about a run from its question to its end, and who says it
public class AgentChannelTests
{
    private static readonly MessageAuthorDto Agent = new("Agent", null, PlanningScenario.ModelName);
    private static readonly MessageAuthorDto Server = new("Server", null, "Server");

    // the answer of a plan stands in the run, the channel only points at it
    [Fact]
    public async Task ChannelTellsTheWholeRunInItsOrder()
    {
        await using var run = await PlannedRun.CreateAsync();
        await run.ApproveAsync();
        var photo = await run.AnswerAsync(run.LaptopId, "Camera.TakePhoto", "\"photo\"");
        var folder = await run.AnswerAsync(run.PhoneId, "Photos.GetFolder", "\"/photos\"");
        var save = await run.AnswerAsync(run.PhoneId, "FileTools.SaveFile", "true");
        await run.WaitForEndAsync();

        Assert.Equal(
        [
            (Phone(run), Question),
            (Agent, PlanProposed(run)),
            (Laptop(run), ToolCallEnded(photo.ToolCallId)),
            (Phone(run), ToolCallEnded(folder.ToolCallId)),
            (Phone(run), ToolCallEnded(save.ToolCallId)),
            (Agent, RunEnded(run))
        ], await ReadAsync(run));
    }

    // no plan and nothing to show about the run, the answer is the whole end
    [Fact]
    public async Task AnswerWithoutAPlanIsOneMessageOfTheAgent()
    {
        await using var host = await GroupsModuleHost.StartAsync(TestContext.Current.CancellationToken, Text("hello"));
        var scenario = await PlanningScenario.CreateAsync(host);
        await scenario.AnswerAsync(host, "save a photo");

        Assert.Equal([(Phone(scenario), Question), (Agent, new MessageContentDto("Text", "hello", null, null, null))], await ReadAsync(host, scenario));
    }

    // the device says that its step failed, the end of the run comes from the server
    [Fact]
    public async Task ServerEndsARunWhoseStepFailed()
    {
        await using var run = await PlannedRun.CreateAsync();
        await run.ApproveAsync();
        var photo = await run.WaitForCallAsync(run.LaptopId, "Camera.TakePhoto");
        await run.Host.ExecuteAsync(new ReportToolCallResultCommand(photo.ToolCallId, run.LaptopId, false, null, "no camera"));
        await run.WaitForEndAsync();

        Assert.Equal([(Phone(run), Question), (Agent, PlanProposed(run)), (Laptop(run), ToolCallEnded(photo.ToolCallId)), (Server, RunEnded(run))],
            await ReadAsync(run));
    }

    [Fact]
    public async Task ServerEndsARejectedPlan()
    {
        await using var run = await PlannedRun.CreateAsync();
        await run.Host.ExecuteAsync(new RejectExecutionPlanCommand(run.Id, run.PhoneId));

        Assert.Equal([(Phone(run), Question), (Agent, PlanProposed(run)), (Server, RunEnded(run))], await ReadAsync(run));
    }

    // the device did not answer, so nothing here is said in its name
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ServerEndsACallTheDeviceDidNotAnswer(bool timedOut)
    {
        var clock = new WorkerClock(new ToolCallTimeoutOptions().CheckInterval);
        await using var run = await PlannedRun.CreateAsync(clock);
        await run.ApproveAsync();
        var photo = await run.WaitForCallAsync(run.LaptopId, "Camera.TakePhoto");
        if (timedOut)
            await clock.AdvancePastCheckAsync(TimeSpan.FromMinutes(6));
        else
            await run.Host.ExecuteAsync(new CancelAgentRunCommand(run.Id, run.PhoneId));

        Assert.Equal(timedOut ? "Failed" : "Cancelled", (await run.WaitForEndAsync()).Status);

        var messages = await ReadAsync(run);
        Assert.Equal([(Phone(run), Question), (Agent, PlanProposed(run))], messages.Take(2));
        // a cancelled run ends before its call does
        Assert.Equal([(Server, RunEnded(run)), (Server, ToolCallEnded(photo.ToolCallId))], messages.Skip(2).OrderBy(m => m.Content.Kind));
    }

    private static MessageAuthorDto Phone(PlannedRun run) => Phone(run.Scenario);
    private static MessageAuthorDto Phone(PlanningScenario scenario) => new("Member", scenario.PhoneId, "Bob-Phone");
    private static MessageAuthorDto Laptop(PlannedRun run) => new("Member", run.LaptopId, "Bob-Laptop");

    private static MessageContentDto Question => new("Text", "save a photo", null, null, null);
    private static MessageContentDto PlanProposed(PlannedRun run) => new("PlanProposed", null, null, run.Id, null);
    private static MessageContentDto RunEnded(PlannedRun run) => new("RunEnded", null, null, run.Id, null);
    private static MessageContentDto ToolCallEnded(Guid toolCallId) => new("ToolCallEnded", null, null, null, toolCallId);

    private static Task<List<(MessageAuthorDto Author, MessageContentDto Content)>> ReadAsync(PlannedRun run) => ReadAsync(run.Host, run.Scenario);

    // the oldest first
    private static async Task<List<(MessageAuthorDto Author, MessageContentDto Content)>> ReadAsync(GroupsModuleHost host, PlanningScenario scenario)
    {
        await host.WaitForEmptyQueuesAsync();
        var page = await scenario.GetMessagesAsync(host, MessageChannel.Agent);
        return Enumerable.Reverse(page.Items).Select(m => (m.Author, m.Content)).ToList();
    }
}
