using Dara.Modules.Groups.Application.Groups.Commands.RenameGroup;
using Dara.Modules.Identity.Integration.Clients;
using Microsoft.Extensions.AI;
using static Dara.Modules.Groups.IntegrationTests.Fakes.ScriptedPlanningChatClient;

namespace Dara.Modules.Groups.IntegrationTests;

// what the model is told about the group; names come from people, so they must never act as a part of the instruction
public class PlanningPromptTests
{
    [Fact]
    public async Task ModelLearnsTheGroupTheClientsWithToolsAndTheQuestion()
    {
        await using var host = await GroupsModuleHost.StartAsync(TestContext.Current.CancellationToken, Text("hello"));
        var scenario = await PlanningScenario.CreateAsync(host);
        await scenario.JoinAsync(host, scenario.StrangerId);
        host.Connections.Disconnect(scenario.StrangerId);

        await scenario.AnswerAsync(host, "what can you do?");

        var (system, user) = ReadPrompt(host);
        Assert.Contains("in the group \"Home\"", system);
        Assert.Contains($"- Bob-Laptop: {PlanningScenario.TakePhotoAlias}\n", system);
        Assert.Contains("- Bob-Phone: ", system);
        // a client that is away cannot do anything
        Assert.DoesNotContain("Eve-Phone", system);
        Assert.Equal("Bob-Phone : what can you do?", user);
    }

    [Fact]
    public async Task NamesThatLookLikePlaceholdersStayNames()
    {
        await using var host = await GroupsModuleHost.StartAsync(TestContext.Current.CancellationToken, Text("hello"));
        var scenario = await PlanningScenario.CreateAsync(host);
        await host.ExecuteAsync(new RenameGroupCommand(scenario.GroupId, "{clients}"));
        await host.EventBus.PublishAsync(new ClientRenamedIntegrationEvent(Guid.NewGuid(), DateTime.UtcNow, scenario.LaptopId, scenario.BobId, "{group}"));
        await host.WaitForEmptyQueuesAsync();

        await scenario.AnswerAsync(host);

        var (system, _) = ReadPrompt(host);
        Assert.Contains("in the group \"{clients}\"", system);
        Assert.Contains("- {group}: ", system);
        Assert.Single(system.Split('\n'), line => line.StartsWith("- Bob-Phone: "));
    }

    private static (string System, string User) ReadPrompt(GroupsModuleHost host)
    {
        var messages = Assert.Single(host.Model.Client.Requests).Messages;
        return (messages.Single(m => m.Role == ChatRole.System).Text.ReplaceLineEndings("\n"), messages.Single(m => m.Role == ChatRole.User).Text);
    }
}
