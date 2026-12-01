using Dara.Server.Modules.Groups.Integration;
using Dara.Server.Modules.Orchestration.Application.AgentRuns.StartAgentRun;
using Dara.Server.Modules.Orchestration.Application.Groups.EditPromptMessagePrefix;
using Dara.Server.Modules.Orchestration.Domain.AgentRuns;
using Dara.Server.Modules.Orchestration.Integration;
using static Dara.Server.Modules.Orchestration.IntegrationTests.Fakes.ScriptedPlanningChatClient;

namespace Dara.Server.Modules.Orchestration.IntegrationTests;

public class StartAgentRunTests
{
    [Fact]
    public async Task MessageWithThePrefixStartsARunAndAnOrdinaryMessageDoesNot()
    {
        await using var host = await OrchestrationModuleHost.StartAsync(TestContext.Current.CancellationToken, Text("nothing to do"));
        var scenario = await PlanningScenario.CreateAsync(host);
        var ordinaryId = Guid.NewGuid();
        var promptId = Guid.NewGuid();

        // both messages go through the inbox handler, only the prompt starts a run
        await host.EventBus.PublishAsync(Message(scenario, ordinaryId, "/promptless talk, not a prompt"));
        await host.EventBus.PublishAsync(Message(scenario, promptId, "/prompt   take a photo  "));

        var started = await host.WaitForPublishedAsync<AgentRunStartedIntegrationEvent>(e => e.MessageId == promptId, "run of the prompt");

        var run = Assert.Single(await scenario.ReadRunsAsync(host));
        Assert.Equal(started.AgentRunId, run.Id.Value);
        Assert.Equal(scenario.PhoneId, started.AuthorId);
        Assert.Equal(scenario.GroupId, started.GroupId);
        Assert.Equal("take a photo", run.Prompt);
        Assert.DoesNotContain(host.Published.OfType<AgentRunStartedIntegrationEvent>(), e => e.MessageId == ordinaryId);
    }

    [Fact]
    public async Task OwnerChangesThePrefixOfPrompts()
    {
        await using var host = await OrchestrationModuleHost.StartAsync(TestContext.Current.CancellationToken, Text("nothing to do"));
        var scenario = await PlanningScenario.CreateAsync(host);
        await host.ExecuteAsync(new EditPromptMessagePrefixCommand(scenario.GroupId, scenario.PhoneId, "/ai"));

        await host.ExecuteAsync(new StartAgentRunCommand(Guid.NewGuid(), scenario.GroupId, scenario.LaptopId, "/prompt take a photo"));
        Assert.Empty(await scenario.ReadRunsAsync(host));

        await host.ExecuteAsync(new StartAgentRunCommand(Guid.NewGuid(), scenario.GroupId, scenario.LaptopId, "/ai take a photo"));
        var run = Assert.Single(await scenario.ReadRunsAsync(host));
        Assert.Equal(scenario.LaptopId, run.AuthorId.Value);
    }

    [Fact]
    public async Task RunKeepsOnlyParticipantsOfTheGroupAndNoApiKey()
    {
        await using var host = await OrchestrationModuleHost.StartAsync(TestContext.Current.CancellationToken, Text("nothing to do"));
        var scenario = await PlanningScenario.CreateAsync(host);

        await host.ExecuteAsync(new StartAgentRunCommand(Guid.NewGuid(), scenario.GroupId, scenario.PhoneId, "/prompt take a photo"));

        var run = Assert.Single(await scenario.ReadRunsAsync(host));
        Assert.Equal("Bob-Phone", run.AuthorName);
        Assert.Equal(new RunSettings("Home", "google", PlanningScenario.ModelName, null), run.Settings);
        Assert.Equal([scenario.TakePhotoId, scenario.SaveFileId, scenario.GetPhotosFolderId],
            run.Tools.OrderBy(t => t.Name, StringComparer.Ordinal).Select(t => t.ToolId.Value));
        Assert.Equal("Bob-Laptop", run.Tools.Single(t => t.ToolId.Value == scenario.TakePhotoId).ParticipantName);
        Assert.DoesNotContain(PlanningScenario.ApiKey, System.Text.Json.JsonSerializer.Serialize(run.Settings));
    }

    [Fact]
    public async Task ToolsOfDevicesOfflineAreLeftOutButTheirOwnerMayStillAsk()
    {
        await using var host = await OrchestrationModuleHost.StartAsync(TestContext.Current.CancellationToken, Text("nothing to do"));
        var scenario = await PlanningScenario.CreateAsync(host);
        host.Presence.SetOffline(scenario.PhoneId);

        await host.ExecuteAsync(new StartAgentRunCommand(Guid.NewGuid(), scenario.GroupId, scenario.PhoneId, "/prompt take a photo"));

        var run = Assert.Single(await scenario.ReadRunsAsync(host));
        Assert.Equal(scenario.PhoneId, run.AuthorId.Value);
        Assert.Equal([scenario.TakePhotoId], run.Tools.Select(t => t.ToolId.Value));
    }

    [Fact]
    public async Task RunWithoutAnyDeviceOnlineIsNotStarted()
    {
        await using var host = await OrchestrationModuleHost.StartAsync(TestContext.Current.CancellationToken);
        var scenario = await PlanningScenario.CreateAsync(host);
        host.Presence.SetOffline(scenario.PhoneId);
        host.Presence.SetOffline(scenario.LaptopId);

        await host.ExecuteAsync(new StartAgentRunCommand(Guid.NewGuid(), scenario.GroupId, scenario.PhoneId, "/prompt take a photo"));

        Assert.Empty(await scenario.ReadRunsAsync(host));
    }

    // a broken rule does not change on a retry, so the queued command ends without a run
    [Fact]
    public async Task StrangerCannotStartARunInTheGroup()
    {
        await using var host = await OrchestrationModuleHost.StartAsync(TestContext.Current.CancellationToken);
        var scenario = await PlanningScenario.CreateAsync(host);

        await host.ExecuteAsync(new StartAgentRunCommand(Guid.NewGuid(), scenario.GroupId, scenario.StrangerId, "/prompt take a photo"));

        Assert.Empty(await scenario.ReadRunsAsync(host));
    }

    private static GroupMessageAddedIntegrationEvent Message(PlanningScenario scenario, Guid messageId, string content)
    {
        return new GroupMessageAddedIntegrationEvent(Guid.NewGuid(), DateTime.UtcNow, messageId, scenario.GroupId, scenario.PhoneId, content);
    }
}
