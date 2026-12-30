using System.Text.Json;
using Dara.Modules.Groups.Application.Members.InternalCommands.CreateMember;
using Dara.Modules.Groups.Domain.GroupMessages;
using Dara.Modules.Groups.Domain.Groups.Rules;
using Dara.Modules.Groups.Integration.AgentRuns;
using static Dara.Modules.Groups.IntegrationTests.Fakes.ScriptedPlanningChatClient;
using static Dara.Testing.BusinessRuleAssert;

namespace Dara.Modules.Groups.IntegrationTests;

public class StartAgentRunTests
{
    [Fact]
    public async Task PromptInTheAgentChannelStartsARunAndAChatMessageDoesNot()
    {
        await using var host = await GroupsModuleHost.StartAsync(TestContext.Current.CancellationToken, Text("nothing to do"));
        var scenario = await PlanningScenario.CreateAsync(host);

        var chat = await scenario.SendAsync(host, scenario.PhoneId, MessageChannel.Chat, "talk, not a prompt");
        var prompt = await scenario.SendAsync(host, scenario.PhoneId, MessageChannel.Agent, "  take a photo  ");

        Assert.Null(chat.AgentRunId);
        Assert.NotNull(prompt.AgentRunId);
        var started = await host.Published.WaitForAsync<AgentRunStartedIntegrationEvent>(e => e.MessageId == prompt.MessageId, "run of the prompt");

        var run = Assert.Single(await scenario.ReadRunsAsync(host));
        Assert.Equal((prompt.AgentRunId, started.AgentRunId), (run.Id.Value, run.Id.Value));
        Assert.Equal((scenario.PhoneId, scenario.GroupId), (started.AuthorId, started.GroupId));
        Assert.Equal(prompt.MessageId, run.MessageId.Value);
    }

    [Fact]
    public async Task RunKeepsOnlyConnectedMembersWithToolsAndNoApiKey()
    {
        await using var host = await GroupsModuleHost.StartAsync(TestContext.Current.CancellationToken, Text("nothing to do"));
        var scenario = await PlanningScenario.CreateAsync(host);
        var tabletId = Guid.NewGuid();
        await host.ExecuteAsync(new CreateMemberCommand(tabletId, scenario.BobId, "PluginHost", "Tablet without tools"));
        await scenario.JoinAsync(host, tabletId);
        host.Connections.Connect(tabletId);
        host.Connections.Disconnect(scenario.LaptopId);

        await scenario.SendAsync(host, scenario.PhoneId, MessageChannel.Agent, "take a photo");

        var run = Assert.Single(await scenario.ReadRunsAsync(host));
        Assert.Equal("Bob-Phone", run.AuthorName);
        Assert.Equal(("google", PlanningScenario.ModelName, scenario.ApiKeyId), (run.Configuration.ProviderName, run.Configuration.ModelName,
            run.Configuration.ApiKeyId?.Value));
        var member = Assert.Single(run.Group.Members);
        Assert.Equal((scenario.PhoneId, "Bob-Phone"), (member.MemberId.Value, member.Name));
        Assert.Equal(["FileTools.SaveFile", "Photos.GetFolder"], member.Tools.Select(t => t.ToolId.MethodKey).Order(StringComparer.Ordinal));
        Assert.DoesNotContain(PlanningScenario.ApiKey, JsonSerializer.Serialize(new { run.Configuration, run.Group }));
    }

    [Fact]
    public async Task StrangerCannotSendAPromptToTheGroup()
    {
        await using var host = await GroupsModuleHost.StartAsync(TestContext.Current.CancellationToken);
        var scenario = await PlanningScenario.CreateAsync(host);

        await AssertBrokenAsync<OnlyActualGroupMemberCanSendMessageRule>(() =>
            scenario.SendAsync(host, scenario.StrangerId, MessageChannel.Agent, "take a photo"));

        Assert.Empty(await scenario.ReadRunsAsync(host));
    }

    [Fact]
    public async Task GroupWithoutAnAgentRefusesAPromptAndKeepsNoMessage()
    {
        await using var host = await GroupsModuleHost.StartAsync(TestContext.Current.CancellationToken);
        var scenario = await PlanningScenario.CreateAsync(host, withAgent: false);

        var chat = await scenario.SendAsync(host, scenario.PhoneId, MessageChannel.Chat, "is anyone home?");
        var before = (await scenario.GetMessagesAsync(host)).Items.Select(m => m.MessageId).ToList();

        await AssertBrokenAsync<AgentMustBeConfiguredRule>(() =>
            scenario.SendAsync(host, scenario.PhoneId, MessageChannel.Agent, "take a photo"));

        Assert.Contains(chat.MessageId, before);
        Assert.Equal(before, (await scenario.GetMessagesAsync(host)).Items.Select(m => m.MessageId));
        Assert.Empty(await scenario.ReadRunsAsync(host));
    }
}
