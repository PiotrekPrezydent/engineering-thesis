using System.Text.Json;
using Dara.BuildingBlocks.Domain.Exceptions;
using Dara.Modules.Groups.Application.GroupMessages.Commands.SendGroupMessage;
using Dara.Modules.Groups.Domain.GroupMessages;
using Dara.Modules.Groups.Domain.Groups.Rules;
using Dara.Modules.Groups.Integration.AgentRuns;
using Microsoft.EntityFrameworkCore;
using static Dara.Modules.Groups.IntegrationTests.Fakes.ScriptedPlanningChatClient;

namespace Dara.Modules.Groups.IntegrationTests;

public class StartAgentRunTests
{
    [Fact]
    public async Task PromptInTheAgentChannelStartsARunAndAChatMessageDoesNot()
    {
        await using var host = await GroupsModuleHost.StartAsync(TestContext.Current.CancellationToken, Text("nothing to do"));
        var scenario = await PlanningScenario.CreateAsync(host);

        var chat = await SendAsync(host, scenario, scenario.PhoneId, MessageChannel.Chat, "talk, not a prompt");
        var prompt = await SendAsync(host, scenario, scenario.PhoneId, MessageChannel.Agent, "  take a photo  ");

        Assert.Null(chat.AgentRunId);
        Assert.NotNull(prompt.AgentRunId);
        var started = await host.WaitForPublishedAsync<AgentRunStartedIntegrationEvent>(e => e.MessageId == prompt.MessageId, "run of the prompt");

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
        host.Connections.Disconnect(scenario.LaptopId);

        await SendAsync(host, scenario, scenario.PhoneId, MessageChannel.Agent, "take a photo");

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

        var exception = await Assert.ThrowsAsync<BusinessRuleValidationException>(() =>
            SendAsync(host, scenario, scenario.StrangerId, MessageChannel.Agent, "take a photo"));

        Assert.IsType<OnlyActualGroupMemberCanSendMessageRule>(exception.BrokenRule);
        Assert.Empty(await scenario.ReadRunsAsync(host));
    }

    // the broken rule rolls the whole command back, so the prompt is not kept either
    [Fact]
    public async Task GroupWithoutAnAgentRefusesAPromptAndKeepsNoMessage()
    {
        await using var host = await GroupsModuleHost.StartAsync(TestContext.Current.CancellationToken);
        var scenario = await PlanningScenario.CreateAsync(host, withAgent: false);

        var exception = await Assert.ThrowsAsync<BusinessRuleValidationException>(() =>
            SendAsync(host, scenario, scenario.PhoneId, MessageChannel.Agent, "take a photo"));

        Assert.IsType<AgentMustBeConfiguredRule>(exception.BrokenRule);
        Assert.Empty(await scenario.ReadRunsAsync(host));
        // the only message is the one about the laptop that joined
        Assert.Equal(0, await host.ReadAsync(read => read.Query<GroupMessage>().CountAsync(m => m.Channel == MessageChannel.Agent)));
    }

    public static Task<SendGroupMessageResult> SendAsync(GroupsModuleHost host, PlanningScenario scenario, Guid authorId,
        MessageChannel channel, string text)
    {
        return host.ExecuteAsync<SendGroupMessageCommand, SendGroupMessageResult>(new SendGroupMessageCommand(scenario.GroupId, authorId, channel, text));
    }
}
