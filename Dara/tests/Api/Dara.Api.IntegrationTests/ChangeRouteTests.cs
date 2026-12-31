using Dara.Api.IntegrationTests.Hosting;
using Dara.Contracts.Groups.Requests;
using Dara.Contracts.Groups.Responses;
using Dara.Contracts.Groups.Routes;
using Dara.Contracts.Http;
using Dara.Contracts.Plugins.Requests;
using Dara.Contracts.Plugins.Responses;
using Dara.Contracts.Plugins.Routes;
using Dara.Contracts.Plugins.Values;

namespace Dara.Api.IntegrationTests;

// every field of a request reaches its own field of the resource: a change goes in through its route and is read back
public class ChangeRouteTests(World world)
{
    [Fact]
    public async Task GroupGetsItsNewNameAndJoinCode()
    {
        var owner = (await world.Host.RegisterAccountAsync("changes-group")).Panel;
        var group = await owner.CreateAsync<CreateGroupResponse>(GroupRoutes.Groups, new CreateGroupRequest("Trip"));
        var expiresAt = new DateTime(2099, 5, 6, 7, 8, 9, DateTimeKind.Utc);

        (await owner.PatchAsync(GroupRoutes.Group(group.GroupId), new RenameGroupRequest("Trip home"))).ShouldBe(204);
        var answer = await owner.PostAsync(GroupRoutes.JoinCode(group.GroupId), new RegenerateJoinCodeRequest(expiresAt));

        answer.ShouldBe(200);
        var code = answer.Read<JoinCodeResponse>();
        var changed = await owner.GetAsync<GroupResponse>(GroupRoutes.Group(group.GroupId));
        Assert.Equal(("Trip home", code), (changed.Name, changed.JoinCode));
        Assert.Equal(expiresAt, code.ExpiresAt);
        Assert.NotEqual(group.JoinCode, code.JoinCode);
    }

    [Fact]
    public async Task ApiKeyIsRenamedAndRemoved()
    {
        var account = await world.Host.RegisterAccountAsync("changes-key");
        var keys = AgentOwnerRoutes.ApiKeys(account.Id);
        var key = await account.Panel.CreateAsync<AddApiKeyResponse>(keys, new AddApiKeyRequest("Key", ScriptModel.Name, "not-a-real-key"));

        (await account.Panel.PatchAsync(AgentOwnerRoutes.ApiKey(account.Id, key.ApiKeyId), new ChangeApiKeyRequest("Private key", null))).ShouldBe(204);
        Assert.Equal([new ApiKeyResponse(key.ApiKeyId, "Private key", ScriptModel.Name)], (await account.Panel.GetAsync<ListResponse<ApiKeyResponse>>(keys)).Items);

        (await account.Panel.DeleteAsync(AgentOwnerRoutes.ApiKey(account.Id, key.ApiKeyId))).ShouldBe(204);
        Assert.Empty((await account.Panel.GetAsync<ListResponse<ApiKeyResponse>>(keys)).Items);
    }

    [Fact]
    public async Task AgentConfigurationIsReplacedAndRemoved()
    {
        var account = await world.Host.RegisterAccountAsync("changes-agent");
        var configurations = AgentOwnerRoutes.AgentConfigurations(account.Id);
        var key = await account.Panel.CreateAsync<AddApiKeyResponse>(AgentOwnerRoutes.ApiKeys(account.Id), new AddApiKeyRequest("Key", ScriptModel.Name, "not-a-real-key"));
        var first = new SaveAgentConfigurationRequest("Agent", ScriptModel.Name, "small", key.ApiKeyId, null, "Be brief");
        var id = (await account.Panel.CreateAsync<AddAgentConfigurationResponse>(configurations, first)).AgentConfigurationId;
        Assert.Equal([ResponseOf(first)], await ReadAsync());

        var second = new SaveAgentConfigurationRequest("Local agent", ScriptModel.Name, "large", null, "https://models.example.test/v1", "Be kind");
        (await account.Panel.PutAsync(AgentOwnerRoutes.AgentConfiguration(account.Id, id), second)).ShouldBe(204);
        Assert.Equal([ResponseOf(second)], await ReadAsync());

        (await account.Panel.DeleteAsync(AgentOwnerRoutes.AgentConfiguration(account.Id, id))).ShouldBe(204);
        Assert.Empty(await ReadAsync());

        async Task<IReadOnlyList<AgentConfigurationResponse>> ReadAsync() =>
            (await account.Panel.GetAsync<ListResponse<AgentConfigurationResponse>>(configurations)).Items;

        AgentConfigurationResponse ResponseOf(SaveAgentConfigurationRequest r) => new(id, r.Name, r.ProviderName, r.ModelName, r.ApiKeyId, r.Endpoint, r.SystemPrompt);
    }

    [Fact]
    public async Task PluginGetsItsNewNameAndDescriptionAndIsRemoved()
    {
        var owner = await world.Host.RegisterAccountAsync("changes-plugin");
        var pluginId = await UploadAsync(owner, "Dice");
        var route = PluginRoutes.Plugin(pluginId);

        (await owner.Panel.PatchAsync(route, new ChangePluginRequest("Coins", "Tosses coins"))).ShouldBe(204);
        var plugin = await owner.Panel.GetAsync<PluginDetailsResponse>(route);
        Assert.Equal(("Coins", "Tosses coins"), (plugin.Name, plugin.Description));

        // its own page still shows it, for the devices that have it
        (await owner.Panel.DeleteAsync(route)).ShouldBe(204);
        Assert.True((await owner.Panel.GetAsync<PluginDetailsResponse>(route)).IsRemoved);
    }

    // the two switches of a parameter have the same type, so each has another value here
    [Fact]
    public async Task DocumentationComesWithTheFormAndIsReplacedLater()
    {
        var owner = await world.Host.RegisterAccountAsync("changes-documentation");
        var pluginId = await UploadAsync(owner, "Picker", Documentation("Picks from a list", isConfigurable: true, isHidden: false));
        Assert.Equal(("Picks from a list", "How many", true, false), await ReadAsync());

        (await owner.Panel.PutAsync(PluginRoutes.Documentation(pluginId), Documentation("Draws lots", isConfigurable: false, isHidden: true))).ShouldBe(204);
        Assert.Equal(("Draws lots", "How many", false, true), await ReadAsync());

        async Task<(string?, string?, bool, bool)> ReadAsync()
        {
            var method = (await owner.Panel.GetAsync<PluginDetailsResponse>(PluginRoutes.Plugin(pluginId))).Methods.Single(m => m.Key == "Randomizer.PickRandom");
            var count = method.Parameters.Single(p => p.Name == "count");
            return (method.Description, count.Description, count.IsConfigurable, count.IsHidden);
        }
    }

    [Fact]
    public async Task FailureOfAnInstallationIsShownWithItsReason()
    {
        var account = await world.Host.RegisterAccountAsync("changes-failure");
        var pluginId = await UploadAsync(account, "Broken");
        var phone = await world.Host.RegisterDeviceAsync(account, "Phone");
        var installationId = (await phone.Caller.CreateAsync<CreatedResponse>(InstallationRoutes.Installations, new InstallPluginRequest(pluginId))).Id;
        await world.Host.Modules.WaitForEmptyQueuesAsync(TestContext.Current.CancellationToken);
        var releaseId = (await phone.Caller.GetAsync<InstallationResponse>(InstallationRoutes.Installation(installationId))).TargetReleaseId;

        (await phone.Caller.PostAsync(InstallationRoutes.Failure(installationId), new ReportInstallationFailureRequest(releaseId, "No space left"))).ShouldBe(204);

        var installation = await phone.Caller.GetAsync<InstallationResponse>(InstallationRoutes.Installation(installationId));
        Assert.Equal((InstallationStatuses.Failed, "No space left"), (installation.Status, installation.FailureReason));
    }

    private static ChangeDocumentationRequest Documentation(string description, bool isConfigurable, bool isHidden) =>
        new([new MethodDocumentationRequest("Randomizer.PickRandom", description, [new ParameterDocumentationRequest("count", "How many", isConfigurable, isHidden)])]);

    private async Task<Guid> UploadAsync(Account owner, string name, ChangeDocumentationRequest? documentation = null)
    {
        var serverId = (await owner.Panel.CreateAsync<CreatedResponse>(StorageServerRoutes.StorageServers,
            new RegisterStorageServerRequest("Files", MemoryFileStorage.TypeName, $"http://{owner.Login}.example.test", null))).Id;
        await world.Host.Modules.WaitForEmptyQueuesAsync(TestContext.Current.CancellationToken);

        var upload = await owner.Panel.SendFormAsync(PluginRoutes.Prefix, SamplePlugin.Form(name, serverId, documentation: documentation));
        upload.ShouldBe(201);
        await world.Host.Modules.WaitForEmptyQueuesAsync(TestContext.Current.CancellationToken);
        return upload.Read<CreatedResponse>().Id;
    }
}
