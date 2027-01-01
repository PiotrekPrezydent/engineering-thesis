using Dara.Api.IntegrationTests.Hosting;
using Dara.Contracts.Groups.Requests;
using Dara.Contracts.Groups.Routes;
using Dara.Contracts.Groups.Values;
using Dara.Contracts.Http;
using Dara.Contracts.Identity.Requests;
using Dara.Contracts.Identity.Routes;
using Dara.Contracts.Notifications;
using Dara.Contracts.Plugins.Requests;
using Dara.Contracts.Plugins.Routes;
using Dara.Contracts.Plugins.Values;
using Dara.Testing;

namespace Dara.Api.IntegrationTests;

// the host of the scenarios: its agents have a model that makes several calls
public sealed class AgentRunHost : IAsyncLifetime
{
    public TestHost Host { get; private set; } = null!;

    public async ValueTask InitializeAsync() => Host = await TestHost.StartAsync(TestContext.Current.CancellationToken, new ScriptModel());

    public ValueTask DisposeAsync() => Host.DisposeAsync();
}

// a prompt from the panel to the answer: every module, http, the hub and the client library together
public class AgentRunTests(AgentRunHost fixture) : IClassFixture<AgentRunHost>
{
    [Fact]
    public async Task ResultOfOneDeviceGoesToTheNextOneAndToTheAnswer()
    {
        var team = await Team.CreateAsync(fixture.Host, "relay");
        var (desk, _) = await team.AddSdkDeviceAsync(team.Friend, "Desk");
        await using var _ = desk;
        var lamp = await team.AddDeviceAsync(team.Author, "Lamp");
        await using var lampOnline = await HubListener.ConnectAsync(lamp.Caller);
        await using var author = await HubListener.ConnectAsync(team.Author.Panel);

        var plan = await team.PlanAsync(
            """Desk_Randomizer_PickRandom {"options":"anna"}""",
            """Lamp_Randomizer_PickRandom {"options":"{{result:1}}, ben"}""",
            "answer: {{result:1}} plays {{result:2}}");
        Assert.Equal("{{result:1}} plays {{result:2}}", plan.AnswerTemplate);
        Assert.Equal([desk.Id, lamp.Id], plan.Steps.Select(s => s.ExecutorId));
        Assert.All(plan.Steps, s => Assert.Equal(PlanStepStatuses.Pending, s.Status));

        await team.ApproveAsync(plan);
        var call = await team.WaitForCallAsync(lamp);
        await lampOnline.WaitForAsync(new ToolCallAssignedNotification(call.ToolCallId, plan.AgentRunId));
        Assert.Equal("Randomizer.PickRandom", call.MethodKey);
        Assert.Equal("""{"options":"anna, ben"}""", call.ArgumentsJson);
        (await lamp.Caller.PostAsync(ToolCallRoutes.Result(call.ToolCallId), new ReportToolCallResultRequest(true, "\"ben\"", null))).ShouldBe(204);

        await author.WaitForAsync(new AgentRunEndedNotification(plan.AgentRunId, AgentRunStatuses.Completed, null));
        var run = await team.ReadRunAsync(plan.AgentRunId);
        Assert.Equal(AgentRunStatuses.Completed, run.Status);
        Assert.Equal("anna plays ben", run.Answer);
        Assert.Equal(["\"anna\"", "\"ben\""], run.Steps.Select(s => s.ResultJson));
    }

    // nothing reaches a device before the author agrees
    [Fact]
    public async Task RejectedPlanRunsNothing()
    {
        var team = await Team.CreateAsync(fixture.Host, "rejected");
        var lamp = await team.AddDeviceAsync(team.Friend, "Lamp");
        await using var lampOnline = await HubListener.ConnectAsync(lamp.Caller);

        var plan = await team.PlanAsync("Lamp_Randomizer_FlipCoin {}", "answer: done");
        (await team.Author.Panel.PostAsync(AgentRunRoutes.Reject(plan.AgentRunId))).ShouldBe(204);

        await lampOnline.WaitForAsync(new AgentRunStatusChangedNotification(plan.AgentRunId, AgentRunStatuses.Rejected));
        Assert.DoesNotContain(lampOnline.Signals, s => s is ToolCallAssignedNotification);
        Assert.All((await team.ReadRunAsync(plan.AgentRunId)).Steps, s => Assert.Equal(PlanStepStatuses.Cancelled, s.Status));
    }

    [Fact]
    public async Task ErrorOfAMethodEndsTheRun()
    {
        var team = await Team.CreateAsync(fixture.Host, "error");
        var (desk, _) = await team.AddSdkDeviceAsync(team.Friend, "Desk");
        await using var _ = desk;

        // the method itself refuses a die with one side
        var plan = await team.PlanAsync("""Desk_Randomizer_RollDice {"notation":"1d1"}""", "Desk_Randomizer_FlipCoin {}", "answer: done");
        await team.ApproveAsync(plan);

        var run = await team.WaitForRunAsync(plan.AgentRunId, AgentRunStatuses.Failed);
        Assert.Equal([PlanStepStatuses.Failed, PlanStepStatuses.Cancelled], run.Steps.Select(s => s.Status));
        Assert.Null(run.Answer);
    }

    // the device may correct itself, because a refused answer does not end the call
    [Fact]
    public async Task AnswerTheServerCannotTakeLeavesTheCallWaiting()
    {
        var team = await Team.CreateAsync(fixture.Host, "refused");
        var lamp = await team.AddDeviceAsync(team.Author, "Lamp");
        await using var lampOnline = await HubListener.ConnectAsync(lamp.Caller);
        await team.ApproveAsync(await team.PlanAsync("Lamp_Randomizer_FlipCoin {}", "answer: done"));
        var call = await team.WaitForCallAsync(lamp);
        var tooLong = new string('x', ToolCallResultLimits.MaxErrorLength + 1);

        (await ReportAsync(true, "heads", null)).ShouldBe(400, "invalid_tool_call_result");
        (await ReportAsync(true, $"\"{new string('x', ToolCallResultLimits.MaxResultJsonLength)}\"", null)).ShouldBe(400, "invalid_tool_call_result");
        (await ReportAsync(false, null, tooLong)).ShouldBe(400, "invalid_tool_call_result");
        (await lamp.Caller.PostAsync(ToolCallRoutes.Reject(call.ToolCallId), new RejectToolCallRequest(tooLong))).ShouldBe(400, "invalid_tool_call_result");
        (await ReportAsync(true, "\"heads\"", null)).ShouldBe(204);

        Task<Answer> ReportAsync(bool succeeded, string? result, string? error) =>
            lamp.Caller.PostAsync(ToolCallRoutes.Result(call.ToolCallId), new ReportToolCallResultRequest(succeeded, result, error));
    }

    [Fact]
    public async Task RefusedCallEndsTheRunWithTheReasonOfTheDevice()
    {
        var team = await Team.CreateAsync(fixture.Host, "refusal");
        var lamp = await team.AddDeviceAsync(team.Author, "Lamp");
        await using var lampOnline = await HubListener.ConnectAsync(lamp.Caller);
        await team.ApproveAsync(await team.PlanAsync("Lamp_Randomizer_FlipCoin {}", "answer: done"));
        var call = await team.WaitForCallAsync(lamp);

        (await lamp.Caller.PostAsync(ToolCallRoutes.Reject(call.ToolCallId), new RejectToolCallRequest("the plugin is switched off"))).ShouldBe(204);

        var run = await team.WaitForRunAsync(call.AgentRunId, AgentRunStatuses.Failed);
        var step = Assert.Single(run.Steps);
        Assert.Equal((PlanStepStatuses.Failed, "the plugin is switched off"), (step.Status, step.FailureReason));
    }

    // the author follows the whole run, a participant its start and end and its own calls, another member the messages
    // of the group, a stranger nothing
    [Fact]
    public async Task SignalsOfARunReachOnlyThoseItConcerns()
    {
        var team = await Team.CreateAsync(fixture.Host, "signals");
        var lamp = await team.AddDeviceAsync(team.Author, "Lamp");
        var fan = await team.AddDeviceAsync(team.Friend, "Fan");
        var guest = await fixture.Host.RegisterDeviceAsync(team.Friend, "Guest");
        await team.JoinAsync(guest.Caller);
        var stranger = await fixture.Host.RegisterAccountAsync("signals-stranger");
        await using var authorOnline = await HubListener.ConnectAsync(team.Author.Panel);
        await using var lampOnline = await HubListener.ConnectAsync(lamp.Caller);
        await using var fanOnline = await HubListener.ConnectAsync(fan.Caller);
        await using var guestOnline = await HubListener.ConnectAsync(guest.Caller);
        await using var strangerOnline = await HubListener.ConnectAsync(stranger.Panel);

        var plan = await team.PlanAsync("Lamp_Randomizer_FlipCoin {}", "Fan_Randomizer_FlipCoin {}", "answer: done");
        await team.ApproveAsync(plan);
        foreach (var device in new[] { lamp, fan })
        {
            var call = await team.WaitForCallAsync(device);
            (await device.Caller.PostAsync(ToolCallRoutes.Result(call.ToolCallId), new ReportToolCallResultRequest(true, "\"heads\"", null))).ShouldBe(204);
        }

        await team.WaitForRunAsync(plan.AgentRunId, AgentRunStatuses.Completed);
        await fixture.Host.Modules.WaitForEmptyQueuesAsync(TestContext.Current.CancellationToken);

        // signals keep their order, so the last one ends the wait for the others
        var last = await team.SendAsync(MessageChannels.Chat, "thank you");
        foreach (var member in new[] { authorOnline, lampOnline, fanOnline, guestOnline })
            await member.WaitForAsync<GroupMessageReceivedNotification>(m => m.MessageId == last.MessageId);
        (await stranger.Panel.PostAsync(GroupRoutes.Groups, new CreateGroupRequest("Alone"))).ShouldBe(201);
        await strangerOnline.WaitForAsync<GroupCreatedNotification>(g => g.Name == "Alone");

        var (runId, first, second) = (plan.AgentRunId, plan.Steps[0].ToolCallId, plan.Steps[1].ToolCallId);
        object started = new AgentRunStartedNotification(runId, team.GroupId, plan.MessageId);
        object approved = new AgentRunStatusChangedNotification(runId, AgentRunStatuses.Executing);
        object ended = new AgentRunEndedNotification(runId, AgentRunStatuses.Completed, null);
        object[] all =
        [
            started, new ExecutionPlanCreatedNotification(runId), approved,
            new PlanStepStatusChangedNotification(runId, first, 1, PlanStepStatuses.Requested),
            new PlanStepStatusChangedNotification(runId, first, 1, PlanStepStatuses.Completed),
            new PlanStepStatusChangedNotification(runId, second, 2, PlanStepStatuses.Requested),
            new PlanStepStatusChangedNotification(runId, second, 2, PlanStepStatuses.Completed),
            ended
        ];

        // the author and the participants follow the whole run, a call goes only to its device
        Assert.Equal(all.Select(s => s.ToString()).Order(), RunSignals(authorOnline));
        Assert.Equal(all.Append(new ToolCallAssignedNotification(first, runId)).Select(s => s.ToString()).Order(), RunSignals(lampOnline));
        Assert.Equal(all.Append(new ToolCallAssignedNotification(second, runId)).Select(s => s.ToString()).Order(), RunSignals(fanOnline));
        Assert.Empty(RunSignals(guestOnline));
        Assert.Contains(guestOnline.Signals, s => s is GroupMessageReceivedNotification m && m.AgentRunId == runId);
        Assert.Single(strangerOnline.Signals, s => s is not ClientConnectionChangedNotification);
    }

    [Fact]
    public async Task OnlyTheAuthorHearsWhyThereIsNoPlan()
    {
        var team = await Team.CreateAsync(fixture.Host, "no-plan");
        var lamp = await team.AddDeviceAsync(team.Friend, "Lamp");
        await using var lampOnline = await HubListener.ConnectAsync(lamp.Caller);
        await using var authorOnline = await HubListener.ConnectAsync(team.Author.Panel);

        // a model that answers with nothing
        var runId = (await team.SendAsync(MessageChannels.Agent, "answer:")).AgentRunId!.Value;
        await authorOnline.WaitForAsync<ExecutionPlanGenerationFailedNotification>(f => f.AgentRunId == runId);
        Assert.Equal(AgentRunStatuses.PlanGenerationFailed, (await team.ReadRunAsync(runId)).Status);

        // signals keep their order, so a later one ends the wait
        await fixture.Host.Modules.WaitForEmptyQueuesAsync(TestContext.Current.CancellationToken);
        var last = await team.SendAsync(MessageChannels.Chat, "never mind");
        await lampOnline.WaitForAsync<GroupMessageReceivedNotification>(m => m.MessageId == last.MessageId);
        Assert.Contains(lampOnline.Signals, s => s is AgentRunStartedNotification started && started.AgentRunId == runId);
        Assert.Contains(new AgentRunStatusChangedNotification(runId, AgentRunStatuses.PlanGenerationFailed), lampOnline.Signals);
        Assert.DoesNotContain(lampOnline.Signals, s => s is ExecutionPlanGenerationFailedNotification);
        Assert.DoesNotContain(authorOnline.Signals, s => s is AgentRunStatusChangedNotification);
    }

    [Fact]
    public async Task CallMadeWhileTheDeviceIsAwayRunsWhenItComesBack()
    {
        var team = await Team.CreateAsync(fixture.Host, "away");
        var (desk, _) = await team.AddSdkDeviceAsync(team.Friend, "Desk");
        await using var _ = desk;
        var plan = await team.PlanAsync("""Desk_Randomizer_PickRandom {"options":"anna"}""", "answer: {{result:1}}");

        await desk.DisconnectAsync();
        await Eventually.WaitUntilAsync(async () => !(await team.FindMemberAsync(desk.Id)).IsConnected, "the device away");
        Assert.Empty(await OfferedToolsAsync(team));
        await team.ApproveAsync(plan);
        await Eventually.WaitUntilAsync(async () => (await team.ReadRunAsync(plan.AgentRunId)).Steps[0].Status == PlanStepStatuses.Requested, "the call of the device");
        await fixture.Host.Modules.WaitForEmptyQueuesAsync(TestContext.Current.CancellationToken);
        Assert.Equal(0, desk.TimesStarted(plan.Steps[0].ToolCallId));

        await desk.ConnectAsync();
        Assert.Equal("anna", (await team.WaitForRunAsync(plan.AgentRunId, AgentRunStatuses.Completed)).Answer);
    }

    [Fact]
    public async Task LostConnectionLosesNoResultAndRepeatsNoCall()
    {
        var team = await Team.CreateAsync(fixture.Host, "lost");
        var (desk, _) = await team.AddSdkDeviceAsync(team.Friend, "Desk");
        await using var _ = desk;
        var interrupted = await team.PlanAsync("""Desk_Randomizer_PickRandom {"options":"anna"}""", "answer: {{result:1}}");
        var toolCallId = interrupted.Steps[0].ToolCallId;

        // the connection breaks after the method started
        desk.HoldCalls();
        await team.ApproveAsync(interrupted);
        await desk.WaitUntilStartedAsync(toolCallId);
        fixture.Host.Modules.Connections.Abort(desk.Id);
        await Eventually.WaitUntilAsync(() => desk.TimesConnected == 2, "the device connected again");

        // a new call makes the device read all its waiting calls, the interrupted one too
        var next = await team.PlanAsync("""Desk_Randomizer_PickRandom {"options":"ben"}""", "answer: {{result:1}}");
        await team.ApproveAsync(next);
        await desk.WaitUntilStartedAsync(next.Steps[0].ToolCallId);
        Assert.Equal(AgentRunStatuses.Executing, (await team.ReadRunAsync(interrupted.AgentRunId)).Status);

        desk.ReleaseCalls();
        Assert.Equal("anna", (await team.WaitForRunAsync(interrupted.AgentRunId, AgentRunStatuses.Completed)).Answer);
        Assert.Equal("ben", (await team.WaitForRunAsync(next.AgentRunId, AgentRunStatuses.Completed)).Answer);
        Assert.Equal(1, desk.TimesStarted(toolCallId));
    }

    // the method would go on for minutes after nobody waits for it
    [Fact]
    public async Task CancelOfTheRunStopsTheMethodOnTheDevice()
    {
        var team = await Team.CreateAsync(fixture.Host, "stop");
        var (desk, _) = await team.AddSdkDeviceAsync(team.Friend, "Desk");
        await using var _ = desk;
        var clockId = await team.UploadPluginAsync("Clock", SamplePlugin.ClockFile);
        await team.Friend.Panel.ActingFor(desk.Id).CreateAsync<CreatedResponse>(InstallationRoutes.Installations, new InstallPluginRequest(clockId));
        await Eventually.WaitUntilAsync(async () => (await team.FindMemberAsync(desk.Id)).ToolCount > Team.ToolCount, "the tools of the clock");
        var plan = await team.PlanAsync("""Desk_Clock_Wait {"seconds":600,"maxWaitSeconds":600}""", "answer: done");
        var toolCallId = plan.Steps[0].ToolCallId;
        await team.ApproveAsync(plan);
        await desk.WaitUntilStartedAsync(toolCallId);

        (await team.Author.Panel.PostAsync(AgentRunRoutes.Cancel(plan.AgentRunId))).ShouldBe(204);

        await desk.WaitUntilEndedAsync(toolCallId);
        Assert.Equal(AgentRunStatuses.Cancelled, (await team.ReadRunAsync(plan.AgentRunId)).Status);
    }

    // nobody knows whether the method did its work, so the author hears about it and the approved call does not run twice
    [Fact]
    public async Task CallCutByAPowerCutFailsAndDoesNotRunAgain()
    {
        var team = await Team.CreateAsync(fixture.Host, "power");
        var (desk, _) = await team.AddSdkDeviceAsync(team.Friend, "Desk");
        await using var _ = desk;
        var plan = await team.PlanAsync("""Desk_Randomizer_PickRandom {"options":"anna"}""", "answer: {{result:1}}");
        var toolCallId = plan.Steps[0].ToolCallId;
        desk.HoldCalls();
        await team.ApproveAsync(plan);
        await desk.WaitUntilStartedAsync(toolCallId);

        await using var restarted = await desk.StartAfterPowerCutAsync();

        var run = await team.WaitForRunAsync(plan.AgentRunId, AgentRunStatuses.Failed);
        Assert.Equal(PlanStepStatuses.Failed, run.Steps[0].Status);
        Assert.Equal(0, restarted.TimesStarted(toolCallId));
    }

    [Fact]
    public async Task ChangedPluginChangesTheToolsOfTheNextRun()
    {
        var team = await Team.CreateAsync(fixture.Host, "tools");
        var (desk, installationId) = await team.AddSdkDeviceAsync(team.Friend, "Desk");
        await using var _ = desk;
        var panel = team.Friend.Panel.ActingFor(desk.Id);
        Assert.Equal(["Randomizer.FlipCoin", "Randomizer.PickRandom", "Randomizer.RollDice", "Randomizer.SplitIntoTeams"], await OfferedToolsAsync(team));

        (await panel.PutAsync(InstallationRoutes.Settings(installationId), new ChangeInstallationSettingsRequest(
            [new InstallationSettingRequest(InstallationSettingKinds.DisableMethod, "Randomizer.FlipCoin", null, null)]))).ShouldBe(204);
        await team.WaitForToolsAsync(desk.Id, Team.ToolCount - 1);
        Assert.Equal(["Randomizer.PickRandom", "Randomizer.RollDice", "Randomizer.SplitIntoTeams"], await OfferedToolsAsync(team));

        (await panel.DeleteAsync(InstallationRoutes.Installation(installationId))).ShouldBe(204);
        await team.WaitForToolsAsync(desk.Id, 0);
        Assert.Empty(await OfferedToolsAsync(team));
    }

    [Fact]
    public async Task SlowDownloadOfOnePluginDoesNotHoldTheCallsOfAnother()
    {
        var team = await Team.CreateAsync(fixture.Host, "slow");
        var slowPluginId = await team.UploadPluginAsync("Slow", SamplePlugin.OtherFile);
        using var slowFile = fixture.Host.Modules.Files.Hold(SamplePlugin.OtherFile);
        await using var desk = await SdkDevice.RegisterAsync(fixture.Host, team.Friend, "Desk");
        await fixture.Host.Modules.WaitForEmptyQueuesAsync(TestContext.Current.CancellationToken);
        var panel = team.Friend.Panel.ActingFor(desk.Id);
        await team.JoinAsync(panel);

        await panel.CreateAsync<CreatedResponse>(InstallationRoutes.Installations, new InstallPluginRequest(slowPluginId));
        await Eventually.WaitUntilAsync(() => slowFile.IsAsked, "the download of the slow plugin");
        await panel.CreateAsync<CreatedResponse>(InstallationRoutes.Installations, new InstallPluginRequest(team.PluginId));
        await team.WaitForToolsAsync(desk.Id, Team.ToolCount);

        var plan = await team.PlanAsync("""Desk_Randomizer_PickRandom {"options":"anna"}""", "answer: {{result:1}}");
        await team.ApproveAsync(plan);
        Assert.Equal("anna", (await team.WaitForRunAsync(plan.AgentRunId, AgentRunStatuses.Completed)).Answer);
    }

    [Fact]
    public async Task CallOfAPluginThatIsStillUpdatedWaitsForItsNewRelease()
    {
        var team = await Team.CreateAsync(fixture.Host, "update");
        var (desk, _) = await team.AddSdkDeviceAsync(team.Author, "Desk");
        await using var _ = desk;
        var plan = await team.PlanAsync("""Desk_Randomizer_PickRandom {"options":"anna"}""", "answer: {{result:1}}");
        var toolCallId = plan.Steps[0].ToolCallId;

        // a device of the owner of the plugin takes a new release by itself
        using var newFile = fixture.Host.Modules.Files.Hold(SamplePlugin.OtherFile);
        var upload = await team.Author.Panel.SendFormAsync(PluginRoutes.Releases(team.PluginId), SamplePlugin.Release(SamplePlugin.OtherFile));
        upload.ShouldBe(201);
        await Eventually.WaitUntilAsync(() => newFile.IsAsked, "the download of the new release");
        await team.ApproveAsync(plan);
        await Eventually.WaitUntilAsync(() => desk.IsAssigned(toolCallId), "the call of the device");

        newFile.Release();
        Assert.Equal("anna", (await team.WaitForRunAsync(plan.AgentRunId, AgentRunStatuses.Completed)).Answer);
        Assert.Equal(upload.Read<CreatedResponse>().Id, desk.ReleaseThatRan(toolCallId));
    }

    // a device goes from the module of the accounts to the members of the groups and to the agent
    [Fact]
    public async Task NewDeviceWorksInTheGroupUntilItIsRevoked()
    {
        var team = await Team.CreateAsync(fixture.Host, "newcomer");
        await using var authorOnline = await HubListener.ConnectAsync(team.Author.Panel);
        await using var friendOnline = await HubListener.ConnectAsync(team.Friend.Panel);

        var (desk, _) = await team.AddSdkDeviceAsync(team.Friend, "Desk");
        await using var _ = desk;
        await friendOnline.WaitForAsync<ClientRegisteredNotification>(c => c.ClientId == desk.Id && c.Name == "Desk");
        await authorOnline.WaitForAsync(new GroupMembersChangedNotification(team.GroupId, desk.Id, GroupMemberChanges.Joined));

        // the agent knows the device by its present name
        (await team.Friend.Panel.PatchAsync(ClientRoutes.Client(desk.Id), new RenameClientRequest("Table"))).ShouldBe(204);
        await Eventually.WaitUntilAsync(async () => (await team.FindMemberAsync(desk.Id)).Name == "Table", "the new name of the member");
        var plan = await team.PlanAsync("""Table_Randomizer_PickRandom {"options":"anna"}""", "answer: {{result:1}}");
        await team.ApproveAsync(plan);
        Assert.Equal("anna", (await team.WaitForRunAsync(plan.AgentRunId, AgentRunStatuses.Completed)).Answer);

        (await team.Friend.Panel.PostAsync(ClientRoutes.Revoke(desk.Id))).ShouldBe(204);
        await Eventually.WaitUntilAsync(async () => (await team.FindMemberAsync(desk.Id)).IsRevoked, "the revoked member");
        Assert.Empty(await OfferedToolsAsync(team));
        Assert.DoesNotContain(authorOnline.Signals, s => s is ClientRegisteredNotification);
    }

    // what the agent of the next run may use; the run ends at once with a text
    private static async Task<IEnumerable<string>> OfferedToolsAsync(Team team)
    {
        var message = await team.SendAsync(MessageChannels.Agent, "answer: nothing to do");
        var run = await team.WaitForRunAsync(message.AgentRunId!.Value, AgentRunStatuses.Completed);
        return run.Tools.Select(t => t.MethodKey).Order(StringComparer.Ordinal);
    }

    // the signals that tell about runs and calls, without the messages of the group
    private static List<string> RunSignals(HubListener listener)
    {
        return listener.Signals
            .Where(s => s is AgentRunStartedNotification or ExecutionPlanCreatedNotification or ExecutionPlanGenerationFailedNotification
                or AgentRunStatusChangedNotification or PlanStepStatusChangedNotification or ToolCallAssignedNotification
                or ToolCallWithdrawnNotification or AgentRunEndedNotification)
            .Select(s => s.ToString()!)
            .Order()
            .ToList();
    }
}
