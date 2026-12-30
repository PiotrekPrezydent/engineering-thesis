using Dara.Modules.Groups.Application.Groups.Commands.CreateGroup;
using Dara.Modules.Groups.Application.Groups.Commands.JoinGroup;
using Dara.Modules.Groups.Application.Groups.Queries.Dtos;
using Dara.Modules.Groups.Domain.AgentRuns.Rules;
using Dara.Modules.Groups.Domain.GroupMessages;
using Dara.Modules.Groups.Domain.Groups.Rules;
using Dara.Modules.Identity.Integration.Clients;
using Dara.Modules.Plugins.Integration.Installations;
using Dara.Modules.Plugins.Integration.Tools;
using Dara.Testing;
using static Dara.Modules.Groups.IntegrationTests.Fakes.ScriptedPlanningChatClient;
using static Dara.Testing.BusinessRuleAssert;

namespace Dara.Modules.Groups.IntegrationTests;

// groups know a client only from the events of identity, and its tools from the events of plugins
public class ClientsAsMembersTests
{
    [Fact]
    public async Task RegisteredClientCanHaveItsGroup()
    {
        await using var host = await GroupsModuleHost.StartAsync(TestContext.Current.CancellationToken);
        var clientId = Guid.NewGuid();

        await host.EventBus.PublishAsync(Registered(clientId, "Panel", "Basic"));
        await host.WaitForEmptyQueuesAsync();
        var created = await host.ExecuteAsync<CreateGroupCommand, CreateGroupResult>(new CreateGroupCommand(clientId, "Home"));

        var group = (await PlanningScenario.GetGroupAsync(host, created.GroupId, clientId))!;
        Assert.Equal("Panel", group.OwnerName);
        Assert.Equal([new GroupMemberDto(clientId, "Panel", "Basic", false, true, 0, false)], group.Members);
    }

    [Fact]
    public async Task RenamedClientHasItsNewNameInItsGroups()
    {
        await using var host = await GroupsModuleHost.StartAsync(TestContext.Current.CancellationToken);
        var scenario = await PlanningScenario.CreateAsync(host);
        await scenario.SendAsync(host, scenario.PhoneId, MessageChannel.Chat, "hello");

        await host.EventBus.PublishAsync(new ClientRenamedIntegrationEvent(Guid.NewGuid(), DateTime.UtcNow, scenario.PhoneId, scenario.BobId, 1, "Pixel"));
        await host.WaitForEmptyQueuesAsync();

        var group = (await scenario.GetGroupAsync(host, scenario.LaptopId))!;
        Assert.Equal(("Pixel", "Pixel"), (group.OwnerName, group.Members[0].Name));
        Assert.Equal("Pixel", Assert.Single(await scenario.GetGroupsAsync(host, scenario.LaptopId)).OwnerName);
        // also under what it wrote before
        var message = (await scenario.GetMessagesAsync(host, MessageChannel.Chat)).Items.Single(m => m.Content.Text == "hello");
        Assert.Equal("Pixel", message.Author.Name);
    }

    // the events of a client may come in another order than they happened
    [Fact]
    public async Task ToolsAndANewNameThatCameBeforeTheClientStay()
    {
        await using var host = await GroupsModuleHost.StartAsync(TestContext.Current.CancellationToken);
        var clientId = Guid.NewGuid();
        await host.EventBus.PublishAsync(new InstalledPluginFunctionsChangedIntegrationEvent(Guid.NewGuid(), DateTime.UtcNow, clientId, Guid.NewGuid(), 1,
            [PlanningScenario.TakePhoto()]));
        await host.EventBus.PublishAsync(new ClientRenamedIntegrationEvent(Guid.NewGuid(), DateTime.UtcNow, clientId, Guid.NewGuid(), 2, "New name"));
        await host.WaitForEmptyQueuesAsync();

        await host.EventBus.PublishAsync(Registered(clientId, "Old name", "PluginHost"));
        await host.WaitForEmptyQueuesAsync();

        var created = await host.ExecuteAsync<CreateGroupCommand, CreateGroupResult>(new CreateGroupCommand(clientId, "Home"));
        Assert.Equal([new GroupMemberDto(clientId, "New name", "PluginHost", false, true, 1, false)],
            (await PlanningScenario.GetGroupAsync(host, created.GroupId, clientId))!.Members);
    }

    // an event that failed once comes again after the later ones
    [Fact]
    public async Task NameThatComesAfterANewerOneChangesNothing()
    {
        await using var host = await GroupsModuleHost.StartAsync(TestContext.Current.CancellationToken);
        var scenario = await PlanningScenario.CreateAsync(host);

        foreach (var (sequence, name) in new[] { (8, "Newer"), (7, "Older") })
        {
            await host.EventBus.PublishAsync(new ClientRenamedIntegrationEvent(Guid.NewGuid(), DateTime.UtcNow, scenario.PhoneId, scenario.BobId, sequence, name));
            await host.WaitForEmptyQueuesAsync();
        }

        Assert.Equal("Newer", (await scenario.GetGroupAsync(host, scenario.LaptopId))!.OwnerName);
    }

    [Fact]
    public async Task RevokedClientLosesItsToolsForGood()
    {
        await using var host = await GroupsModuleHost.StartAsync(TestContext.Current.CancellationToken, Text("nothing to do"));
        var scenario = await PlanningScenario.CreateAsync(host);

        await RevokeLaptopAsync(host, scenario);
        await host.EventBus.PublishAsync(new InstalledPluginFunctionsChangedIntegrationEvent(Guid.NewGuid(), DateTime.UtcNow, scenario.LaptopId,
            scenario.LaptopInstallationId, 99, [PlanningScenario.TakePhoto()]));
        await host.WaitForEmptyQueuesAsync();

        // it stays in the group as history
        var laptop = (await scenario.GetGroupAsync(host, scenario.PhoneId))!.Members.Single(m => m.MemberId == scenario.LaptopId);
        Assert.Equal((true, 0), (laptop.IsRevoked, laptop.ToolCount));

        // and the agent plans without it, also when its connection is still open
        await scenario.StartRunAsync(host, "take a photo");
        await Eventually.WaitUntilAsync(() => host.Model.Client.Requests.Count == 1, "the question to the model");
        Assert.Equal([PlanningScenario.SaveFileAlias, PlanningScenario.GetFolderAlias],
            host.Model.Client.Requests[0].Tools.Select(t => t.Name).Order(StringComparer.Ordinal));
    }

    [Fact]
    public async Task RevokedClientNeitherWritesNorJoins()
    {
        await using var host = await GroupsModuleHost.StartAsync(TestContext.Current.CancellationToken);
        var scenario = await PlanningScenario.CreateAsync(host);
        var garage = await host.ExecuteAsync<CreateGroupCommand, CreateGroupResult>(new CreateGroupCommand(scenario.StrangerId, "Garage"));

        await RevokeLaptopAsync(host, scenario);

        await AssertBrokenAsync<AuthorMustNotBeRevokedRule>(() => scenario.SendAsync(host, scenario.LaptopId, MessageChannel.Chat, "hello"));
        await AssertBrokenAsync<AuthorMustNotBeRevokedRule>(() => scenario.SendAsync(host, scenario.LaptopId, MessageChannel.Agent, "take a photo"));
        await AssertBrokenAsync<RevokedMemberCannotJoinRule>(() => host.ExecuteAsync(new JoinGroupCommand(garage.GroupId, scenario.LaptopId, garage.JoinCode)));
    }

    private static ClientRegisteredIntegrationEvent Registered(Guid clientId, string name, string kind) =>
        new(Guid.NewGuid(), DateTime.UtcNow, clientId, Guid.NewGuid(), kind, name, false);

    private static async Task RevokeLaptopAsync(GroupsModuleHost host, PlanningScenario scenario)
    {
        await host.EventBus.PublishAsync(new ClientRevokedIntegrationEvent(Guid.NewGuid(), DateTime.UtcNow, scenario.LaptopId, scenario.BobId, "PluginHost", scenario.PhoneId));
        await host.WaitForEmptyQueuesAsync();
    }
}
