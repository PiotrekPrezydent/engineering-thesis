using Dara.BuildingBlocks.Domain.Exceptions;
using Dara.Modules.Groups.Application.AgentOwners.Commands.AddAgentConfiguration;
using Dara.Modules.Groups.Application.AgentOwners.Commands.RemoveAgentConfiguration;
using Dara.Modules.Groups.Application.AgentOwners.Queries.Dtos;
using Dara.Modules.Groups.Application.AgentOwners.Queries.GetApiKeys;
using Dara.Modules.Groups.Application.Groups.Commands.ChooseGroupAgent;
using Dara.Modules.Groups.Application.Groups.Queries.Dtos;
using Dara.Modules.Groups.Application.Groups.Queries.GetGroupAgent;
using Dara.Modules.Groups.Domain.Groups.Rules;

namespace Dara.Modules.Groups.IntegrationTests;

// the group points at a configuration of its owner's account; who may read it is a permission of the host
public class GroupAgentTests
{
    [Fact]
    public async Task GroupShowsTheChosenConfigurationAndTheAccountNeverShowsTheKey()
    {
        await using var host = await GroupsModuleHost.StartAsync(TestContext.Current.CancellationToken);
        var scenario = await PlanningScenario.CreateAsync(host);

        var agent = await GetAsync(host, scenario.GroupId);

        Assert.Equal(new GroupAgentDto(scenario.GroupId, scenario.ConfigurationId, "default", "google", PlanningScenario.ModelName), agent);
        Assert.Equal([new ApiKeyDto(scenario.ApiKeyId, "main", "google")],
            await host.QueryAsync<GetApiKeysQuery, List<ApiKeyDto>>(new GetApiKeysQuery(scenario.BobId)));
        Assert.Null(await GetAsync(host, Guid.NewGuid()));
    }

    [Fact]
    public async Task OnlyTheOwnerChoosesAndOnlyAConfigurationOfItsAccount()
    {
        await using var host = await GroupsModuleHost.StartAsync(TestContext.Current.CancellationToken);
        var scenario = await PlanningScenario.CreateAsync(host, withAgent: false);
        var eves = await host.ExecuteAsync<AddAgentConfigurationCommand, Guid>(
            new AddAgentConfigurationCommand(scenario.EveId, "eve", "google", "dev", null, null, ""));

        await AssertBrokenAsync<OnlyGroupOwnerCanChooseAgentRule>(() =>
            host.ExecuteAsync(new ChooseGroupAgentCommand(scenario.GroupId, scenario.LaptopId, scenario.ConfigurationId)));
        await AssertBrokenAsync<AgentConfigurationMustBelongToGroupOwnerRule>(() =>
            host.ExecuteAsync(new ChooseGroupAgentCommand(scenario.GroupId, scenario.PhoneId, eves)));
        Assert.Null((await GetAsync(host, scenario.GroupId))!.AgentConfigurationId);

        await host.ExecuteAsync(new ChooseGroupAgentCommand(scenario.GroupId, scenario.PhoneId, scenario.ConfigurationId));
        Assert.Equal(scenario.ConfigurationId, (await GetAsync(host, scenario.GroupId))!.AgentConfigurationId);

        // without a configuration the group has no agent
        await host.ExecuteAsync(new ChooseGroupAgentCommand(scenario.GroupId, scenario.PhoneId, null));
        Assert.Equal(new GroupAgentDto(scenario.GroupId, null, null, null, null), await GetAsync(host, scenario.GroupId));
    }

    [Fact]
    public async Task RemovedConfigurationLeavesItsGroupsWithoutAnAgent()
    {
        await using var host = await GroupsModuleHost.StartAsync(TestContext.Current.CancellationToken);
        var scenario = await PlanningScenario.CreateAsync(host);

        await host.ExecuteAsync(new RemoveAgentConfigurationCommand(scenario.BobId, scenario.ConfigurationId));

        await GroupsModuleHost.WaitUntilAsync(async () => (await GetAsync(host, scenario.GroupId))!.AgentConfigurationId is null,
            "the group lost its agent");
    }

    private static Task<GroupAgentDto?> GetAsync(GroupsModuleHost host, Guid groupId)
    {
        return host.QueryAsync<GetGroupAgentQuery, GroupAgentDto?>(new GetGroupAgentQuery(groupId));
    }

    private static async Task AssertBrokenAsync<TRule>(Func<Task> action)
    {
        var exception = await Assert.ThrowsAsync<BusinessRuleValidationException>(action);
        Assert.IsType<TRule>(exception.BrokenRule);
    }
}
