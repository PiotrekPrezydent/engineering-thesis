using Dara.BuildingBlocks.Application.Outbound;
using Dara.Contracts.Groups.Values;
using Dara.Modules.Groups.Application.AgentOwners;
using Dara.Modules.Groups.Application.AgentOwners.Commands.AddAgentConfiguration;
using Dara.Modules.Groups.Application.AgentOwners.Commands.AddApiKey;
using Dara.Modules.Groups.Application.AgentOwners.Commands.ChangeAgentConfiguration;
using Dara.Modules.Groups.Application.AgentOwners.Commands.ChangeApiKey;
using Dara.Modules.Groups.Application.AgentOwners.Commands.RemoveAgentConfiguration;
using Dara.Modules.Groups.Application.AgentOwners.Commands.RemoveApiKey;
using Dara.Modules.Groups.Application.AgentOwners.Queries.Dtos;
using Dara.Modules.Groups.Application.AgentOwners.Queries.GetAgentConfigurations;
using Dara.Modules.Groups.Application.AgentOwners.Queries.GetApiKeys;
using Dara.Modules.Groups.Application.AgentRuns.InternalCommands.GenerateExecutionPlan;
using Dara.Modules.Groups.Domain.AgentOwners.Rules;
using Dara.Modules.Groups.Integration.AgentRuns;
using Dara.Testing;
using Microsoft.Extensions.AI;
using static Dara.Modules.Groups.IntegrationTests.Fakes.ScriptedPlanningChatClient;
using static Dara.Testing.BusinessRuleAssert;

namespace Dara.Modules.Groups.IntegrationTests;

// the keys and configurations of an account, checked by what the next run of its group sends to the model
public class AccountSettingsTests
{
    [Fact]
    public async Task ChangedKeyIsUsedByTheNextRun()
    {
        await using var host = await GroupsModuleHost.StartAsync(TestContext.Current.CancellationToken, Text("one"), Text("two"), Text("three"));
        var scenario = await PlanningScenario.CreateAsync(host);

        await host.ExecuteAsync(new ChangeApiKeyCommand(scenario.BobId, scenario.ApiKeyId, "renamed", null));
        await scenario.AnswerAsync(host);
        await host.ExecuteAsync(new ChangeApiKeyCommand(scenario.BobId, scenario.ApiKeyId, null, "a-new-key"));
        await scenario.AnswerAsync(host);

        // the name alone changed nothing, and the new key kept the name
        Assert.Equal([PlanningScenario.ApiKey, "a-new-key"], host.Model.CreatedClients.Select(c => c.ApiKey));
        Assert.Equal([new ApiKeyDto(scenario.ApiKeyId, "renamed", "google")], await GetKeysAsync(host, scenario.BobId));
    }

    [Fact]
    public async Task ChangedConfigurationIsUsedByTheNextRun()
    {
        await using var host = await GroupsModuleHost.StartAsync(TestContext.Current.CancellationToken, Text("one"));
        var scenario = await PlanningScenario.CreateAsync(host);

        await host.ExecuteAsync(new ChangeAgentConfigurationCommand(scenario.BobId, scenario.ConfigurationId, " better ", "google", " gemini-better ",
            scenario.ApiKeyId, "https://models.example/v1", " Answer in Polish. "));
        await scenario.AnswerAsync(host);

        Assert.Equal([new AgentConfigurationDto(scenario.ConfigurationId, "better", "google", "gemini-better", scenario.ApiKeyId, "https://models.example/v1", "Answer in Polish.")],
            await GetConfigurationsAsync(host, scenario.BobId));
        Assert.Equal([(PlanningScenario.ApiKey, "gemini-better", new Uri("https://models.example/v1"))], host.Model.CreatedClients);
        Assert.EndsWith("Answer in Polish.", Assert.Single(host.Model.Client.Requests).Messages.Single(m => m.Role == ChatRole.System).Text);
    }

    [Fact]
    public async Task KeyOfAConfigurationStaysUntilTheConfigurationIsRemoved()
    {
        await using var host = await GroupsModuleHost.StartAsync(TestContext.Current.CancellationToken);
        var scenario = await PlanningScenario.CreateAsync(host);
        var spareId = await AddKeyAsync(host, scenario.BobId, "spare");

        await AssertBrokenAsync<ApiKeyInUseCannotBeRemovedRule>(() => host.ExecuteAsync(new RemoveApiKeyCommand(scenario.BobId, scenario.ApiKeyId)));
        await host.ExecuteAsync(new RemoveApiKeyCommand(scenario.BobId, spareId));
        Assert.Equal([scenario.ApiKeyId], (await GetKeysAsync(host, scenario.BobId)).Select(k => k.ApiKeyId));

        await host.ExecuteAsync(new RemoveAgentConfigurationCommand(scenario.BobId, scenario.ConfigurationId));
        await host.ExecuteAsync(new RemoveApiKeyCommand(scenario.BobId, scenario.ApiKeyId));
        Assert.Empty(await GetKeysAsync(host, scenario.BobId));
        Assert.Empty(await GetConfigurationsAsync(host, scenario.BobId));
    }

    [Fact]
    public async Task RunWhoseKeyWasRemovedBeforeThePlanFailsWithTheReason()
    {
        await using var host = await GroupsModuleHost.StartAsync(TestContext.Current.CancellationToken, Text("hello"));
        var scenario = await PlanningScenario.CreateAsync(host);
        await host.StopWorkersAsync();
        var runId = await scenario.StartRunAsync(host);
        await host.ExecuteAsync(new RemoveAgentConfigurationCommand(scenario.BobId, scenario.ConfigurationId));
        await host.ExecuteAsync(new RemoveApiKeyCommand(scenario.BobId, scenario.ApiKeyId));

        await host.ExecuteAsync(new GenerateExecutionPlanCommand(runId, scenario.BobId));

        var run = await PlanningScenario.GetRunAsync(host, runId);
        Assert.Equal("PlanGenerationFailed", run.Status);
        Assert.Contains("api key", run.FailureReason);
        Assert.Contains("removed", run.FailureReason);
        Assert.Empty(host.Model.CreatedClients);
    }

    // a new key of the server reads what the old one encrypted; a rename is enough to write the key of the model with the new one
    [Fact]
    public async Task RenamedKeyNoLongerNeedsTheOldKeyOfTheServer()
    {
        var database = InMemoryDatabase.Create();
        var (oldKey, newKey) = (ServerKeys.NewKey(), ServerKeys.NewKey());
        PlanningScenario scenario;
        await using (var before = await StartAsync(new ServerKeys(oldKey, 1)))
            scenario = await PlanningScenario.CreateAsync(before);

        // without the rename the key would be lost together with the old key of the server
        await using (var withoutOldKey = await StartAsync(new ServerKeys(newKey, 2)))
        {
            var runId = await scenario.StartRunAsync(withoutOldKey);
            await withoutOldKey.Published.WaitForAsync<ExecutionPlanGenerationFailedIntegrationEvent>(e => e.AgentRunId == runId, "the failure of the plan");
            var run = await PlanningScenario.GetRunAsync(withoutOldKey, runId);
            Assert.Equal(("PlanGenerationFailed", "the api key cannot be read, enter it again"), (run.Status, run.FailureReason));
            Assert.Empty(withoutOldKey.Model.CreatedClients);
        }

        await using (var withBothKeys = await StartAsync(new ServerKeys(newKey, 2, oldKey)))
            await withBothKeys.ExecuteAsync(new ChangeApiKeyCommand(scenario.BobId, scenario.ApiKeyId, "renamed", null));

        await using var after = await StartAsync(new ServerKeys(newKey, 2));
        await scenario.AnswerAsync(after);
        Assert.Equal(PlanningScenario.ApiKey, Assert.Single(after.Model.CreatedClients).ApiKey);

        Task<GroupsModuleHost> StartAsync(ServerKeys keys) =>
            GroupsModuleHost.StartAsync(TestContext.Current.CancellationToken, new GroupsHostSettings(Database: database, Keys: keys), Text("hello"));
    }

    // eve knows the ids, but they are not hers
    [Fact]
    public async Task SettingsOfAnotherAccountDoNotExist()
    {
        await using var host = await GroupsModuleHost.StartAsync(TestContext.Current.CancellationToken);
        var scenario = await PlanningScenario.CreateAsync(host);
        await AddKeyAsync(host, scenario.EveId, "eves");

        await AssertBrokenAsync<ApiKeyMustExistRule>(() => host.ExecuteAsync(new ChangeApiKeyCommand(scenario.EveId, scenario.ApiKeyId, "mine", "mine")));
        await AssertBrokenAsync<ApiKeyMustExistRule>(() => host.ExecuteAsync(new RemoveApiKeyCommand(scenario.EveId, scenario.ApiKeyId)));
        await AssertBrokenAsync<ApiKeyMustExistRule>(() => AddConfigurationAsync(host, scenario.EveId, apiKeyId: scenario.ApiKeyId));
        await AssertBrokenAsync<AgentConfigurationMustExistRule>(() => ChangeConfigurationAsync(host, scenario, userId: scenario.EveId));
        await AssertBrokenAsync<AgentConfigurationMustExistRule>(() =>
            host.ExecuteAsync(new RemoveAgentConfigurationCommand(scenario.EveId, scenario.ConfigurationId)));

        Assert.Equal([new ApiKeyDto(scenario.ApiKeyId, "main", "google")], await GetKeysAsync(host, scenario.BobId));
        Assert.Equal("default", Assert.Single(await GetConfigurationsAsync(host, scenario.BobId)).Name);
        Assert.Equal("eves", Assert.Single(await GetKeysAsync(host, scenario.EveId)).Name);
        Assert.Empty(await GetConfigurationsAsync(host, scenario.EveId));
    }

    [Fact]
    public async Task OnlyAProviderTheServerKnowsIsAccepted()
    {
        await using var host = await GroupsModuleHost.StartAsync(TestContext.Current.CancellationToken, Text("hello"));
        var scenario = await PlanningScenario.CreateAsync(host);

        await Assert.ThrowsAsync<UnknownModelProviderException>(() => AddKeyAsync(host, scenario.EveId, "typo", "gogle"));
        await Assert.ThrowsAsync<UnknownModelProviderException>(() => AddConfigurationAsync(host, scenario.EveId, provider: "gogle"));
        await Assert.ThrowsAsync<UnknownModelProviderException>(() => ChangeConfigurationAsync(host, scenario, provider: "gogle", withKey: false));

        // the account of eve is as empty as before, and bob's group still has a working agent
        Assert.Empty(await GetKeysAsync(host, scenario.EveId));
        Assert.Empty(await GetConfigurationsAsync(host, scenario.EveId));
        await scenario.AnswerAsync(host);
    }

    [Fact]
    public async Task ProviderIsKnownInAnyLetterCase()
    {
        await using var host = await GroupsModuleHost.StartAsync(TestContext.Current.CancellationToken, Text("hello"));
        var scenario = await PlanningScenario.CreateAsync(host);
        var keyId = await AddKeyAsync(host, scenario.BobId, "loud", " GOOGLE ");

        await ChangeConfigurationAsync(host, scenario, provider: "Google", keyId: keyId);
        await scenario.AnswerAsync(host);

        Assert.Equal("another-key", Assert.Single(host.Model.CreatedClients).ApiKey);
    }

    [Fact]
    public async Task KeyOfAnotherProviderDoesNotFitAConfiguration()
    {
        await using var host = await GroupsModuleHost.StartAsync(TestContext.Current.CancellationToken, new GroupsHostSettings(RealProviders: true));
        var scenario = await PlanningScenario.CreateAsync(host);

        await AssertBrokenAsync<ApiKeyProviderMustMatchRule>(() => AddConfigurationAsync(host, scenario.BobId, "openai", scenario.ApiKeyId));
        await AssertBrokenAsync<ApiKeyProviderMustMatchRule>(() => ChangeConfigurationAsync(host, scenario, provider: "openai"));

        Assert.Equal("google", Assert.Single(await GetConfigurationsAsync(host, scenario.BobId)).ProviderName);
    }

    // the model would be asked by the server, so an account may not point it at the network of the server
    [Theory]
    [InlineData("http://127.0.0.1:4001/v1")]
    [InlineData("http://localhost:4001/v1")]
    [InlineData("http://192.168.1.10/v1")]
    [InlineData("http://10.0.0.7:8080")]
    [InlineData("http://[::1]:4001/")]
    [InlineData("http://169.254.169.254/latest/meta-data")]
    public async Task PrivateAddressIsRefusedInANewAndInAChangedConfiguration(string endpoint)
    {
        await using var host = await GroupsModuleHost.StartAsync(TestContext.Current.CancellationToken, new GroupsHostSettings(AllowedPrivateHost: "127.0.0.1:4000"));
        var scenario = await PlanningScenario.CreateAsync(host);

        await Assert.ThrowsAsync<OutboundAddressRefusedException>(() => AddConfigurationAsync(host, scenario.BobId, apiKeyId: scenario.ApiKeyId, endpoint: endpoint));
        await Assert.ThrowsAsync<OutboundAddressRefusedException>(() => ChangeConfigurationAsync(host, scenario, endpoint: endpoint));

        Assert.Null(Assert.Single(await GetConfigurationsAsync(host, scenario.BobId)).Endpoint);
    }

    [Fact]
    public async Task PrivateAddressOnTheListOfTheOperatorIsAccepted()
    {
        await using var host = await GroupsModuleHost.StartAsync(TestContext.Current.CancellationToken, new GroupsHostSettings(AllowedPrivateHost: "127.0.0.1:4000"));
        var scenario = await PlanningScenario.CreateAsync(host);
        const string endpoint = "http://127.0.0.1:4000/v1";

        await AddConfigurationAsync(host, scenario.BobId, apiKeyId: scenario.ApiKeyId, endpoint: endpoint);
        await ChangeConfigurationAsync(host, scenario, endpoint: endpoint);

        Assert.Equal([endpoint, endpoint], (await GetConfigurationsAsync(host, scenario.BobId)).Select(c => c.Endpoint));
    }

    // the address of google is fixed, so an endpoint would be saved and never used
    [Fact]
    public async Task EndpointOfAProviderThatHasItsOwnIsRefused()
    {
        await using var host = await GroupsModuleHost.StartAsync(TestContext.Current.CancellationToken, new GroupsHostSettings(RealProviders: true));
        var scenario = await PlanningScenario.CreateAsync(host);
        const string endpoint = "https://models.example/v1";

        var refused = await Assert.ThrowsAsync<EndpointNotAcceptedException>(() => AddConfigurationAsync(host, scenario.BobId, endpoint: endpoint));
        await Assert.ThrowsAsync<EndpointNotAcceptedException>(() => ChangeConfigurationAsync(host, scenario, endpoint: endpoint));

        Assert.Contains("openai", refused.Message);
        Assert.Null(Assert.Single(await GetConfigurationsAsync(host, scenario.BobId)).Endpoint);
    }

    [Fact]
    public async Task ConfigurationWithoutTheKeyItsProviderNeedsIsRefused()
    {
        await using var host = await GroupsModuleHost.StartAsync(TestContext.Current.CancellationToken, new GroupsHostSettings(RealProviders: true));
        var scenario = await PlanningScenario.CreateAsync(host);

        await Assert.ThrowsAsync<ApiKeyRequiredException>(() => AddConfigurationAsync(host, scenario.BobId, "google"));
        await Assert.ThrowsAsync<ApiKeyRequiredException>(() => ChangeConfigurationAsync(host, scenario, withKey: false));
        // without an endpoint it is the cloud of openai
        await Assert.ThrowsAsync<ApiKeyRequiredException>(() => AddConfigurationAsync(host, scenario.BobId, "openai"));

        await AddConfigurationAsync(host, scenario.BobId, "google", scenario.ApiKeyId);
        // an own model server may work without one
        await AddConfigurationAsync(host, scenario.BobId, "openai", endpoint: "https://models.example/v1");
        Assert.Equal(3, (await GetConfigurationsAsync(host, scenario.BobId)).Count);
    }

    // a pasted key often brings a space or a new line, and no answer shows the key, so nobody would see why the provider refuses it
    [Fact]
    public async Task KeyIsSavedWithoutTheSpacesAroundItAndNeverEmpty()
    {
        await using var host = await GroupsModuleHost.StartAsync(TestContext.Current.CancellationToken, Text("hello"));
        var scenario = await PlanningScenario.CreateAsync(host);

        await AssertBrokenAsync<PlainApiKeyMustBeValidRule>(() =>
            host.ExecuteAsync<AddApiKeyCommand, Guid>(new AddApiKeyCommand(scenario.BobId, "empty", "google", "  ")));
        await AssertBrokenAsync<PlainApiKeyMustBeValidRule>(() =>
            host.ExecuteAsync(new ChangeApiKeyCommand(scenario.BobId, scenario.ApiKeyId, null, "  ")));
        await host.ExecuteAsync(new ChangeApiKeyCommand(scenario.BobId, scenario.ApiKeyId, null, " a-new-key\n"));

        await scenario.AnswerAsync(host);
        Assert.Equal("a-new-key", Assert.Single(host.Model.CreatedClients).ApiKey);
    }

    // the panel lets choose a provider from the list of the contracts
    [Fact]
    public async Task ServerKnowsEveryProviderOfTheContracts()
    {
        await using var host = await GroupsModuleHost.StartAsync(TestContext.Current.CancellationToken, new GroupsHostSettings(RealProviders: true));
        var scenario = await PlanningScenario.CreateAsync(host);

        foreach (var provider in ModelProviderNames.All)
            await AddKeyAsync(host, scenario.BobId, provider, provider);

        Assert.Equal(ModelProviderNames.All, (await GetKeysAsync(host, scenario.BobId)).Select(k => k.ProviderName).Distinct());
    }

    [Theory]
    [InlineData("models.example/v1")]
    [InlineData("ftp://models.example/v1")]
    [InlineData("not an address")]
    public async Task EndpointThatIsNotAWebAddressIsRefused(string endpoint)
    {
        await using var host = await GroupsModuleHost.StartAsync(TestContext.Current.CancellationToken);
        var scenario = await PlanningScenario.CreateAsync(host);

        await AssertBrokenAsync<EndpointMustBeAbsoluteHttpUriRule>(() => AddConfigurationAsync(host, scenario.BobId, endpoint: endpoint));
        await AssertBrokenAsync<EndpointMustBeAbsoluteHttpUriRule>(() => ChangeConfigurationAsync(host, scenario, endpoint: endpoint));
    }

    private static Task<Guid> AddKeyAsync(GroupsModuleHost host, Guid userId, string name, string provider = "google") =>
        host.ExecuteAsync<AddApiKeyCommand, Guid>(new AddApiKeyCommand(userId, name, provider, "another-key"));

    private static Task<Guid> AddConfigurationAsync(GroupsModuleHost host, Guid userId, string provider = "google", Guid? apiKeyId = null, string? endpoint = null) =>
        host.ExecuteAsync<AddAgentConfigurationCommand, Guid>(new AddAgentConfigurationCommand(userId, "another", provider, "model", apiKeyId, endpoint, ""));

    // the configuration of bob's group
    private static Task ChangeConfigurationAsync(GroupsModuleHost host, PlanningScenario scenario, string provider = "google", Guid? keyId = null,
        string? endpoint = null, Guid? userId = null, bool withKey = true) =>
        host.ExecuteAsync(new ChangeAgentConfigurationCommand(userId ?? scenario.BobId, scenario.ConfigurationId, "default", provider, PlanningScenario.ModelName,
            withKey ? keyId ?? scenario.ApiKeyId : null, endpoint, ""));

    private static Task<List<ApiKeyDto>> GetKeysAsync(GroupsModuleHost host, Guid userId) =>
        host.QueryAsync<GetApiKeysQuery, List<ApiKeyDto>>(new GetApiKeysQuery(userId));

    private static Task<List<AgentConfigurationDto>> GetConfigurationsAsync(GroupsModuleHost host, Guid userId) =>
        host.QueryAsync<GetAgentConfigurationsQuery, List<AgentConfigurationDto>>(new GetAgentConfigurationsQuery(userId));
}
