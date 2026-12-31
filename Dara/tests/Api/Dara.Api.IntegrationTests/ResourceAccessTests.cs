using Dara.Api.IntegrationTests.Hosting;
using Dara.Api.IntegrationTests.Routes;
using Dara.Contracts.Authorization.Requests;
using Dara.Contracts.Authorization.Routes;
using Dara.Contracts.Groups.Requests;
using Dara.Contracts.Groups.Responses;
using Dara.Contracts.Groups.Routes;
using Dara.Contracts.Http;
using Dara.Contracts.Plugins.Requests;
using Dara.Contracts.Plugins.Responses;
using Dara.Contracts.Plugins.Routes;

namespace Dara.Api.IntegrationTests;

// what the table of routes cannot say about somebody else's resources: ids in bodies and in lists
public class ResourceAccessTests(World world)
{
    // the id of the account is right, the id below it belongs to somebody else
    [Theory]
    [InlineData("PATCH /users/{userId:guid}/agent-api-keys/{apiKeyId:guid}")]
    [InlineData("DELETE /users/{userId:guid}/agent-api-keys/{apiKeyId:guid}")]
    [InlineData("PUT /users/{userId:guid}/agent-configurations/{configurationId:guid}")]
    [InlineData("DELETE /users/{userId:guid}/agent-configurations/{configurationId:guid}")]
    public async Task ForeignKeyOrConfigurationIsNotReachedThroughTheOwnAccount(string name)
    {
        var answer = await ApiRoutes.Find(name).SendAsync(world.Carol.Panel, world.Ids with { User = world.Carol.Id });

        answer.ShouldBe(404, "not_found");
    }

    [Fact]
    public async Task AgentOfAnotherAccountCannotBeChosenForAGroup()
    {
        var created = await world.CarolsPhone.Caller.PostAsync(GroupRoutes.Groups, new CreateGroupRequest("Carol's group"));
        var groupId = created.Read<CreateGroupResponse>().GroupId;

        var answer = await world.CarolsPhone.Caller.PutAsync(GroupRoutes.Agent(groupId), new ChooseGroupAgentRequest(world.Ids.Configuration));

        answer.ShouldBe(404, "not_found");
    }

    [Fact]
    public async Task ReaderOfAServerCannotAddAPluginToIt()
    {
        var answer = await world.Ben.Panel.SendFormAsync(PluginRoutes.Prefix, SamplePlugin.Form("Ben's plugin", world.Ids.Server));

        answer.ShouldBe(403, "forbidden");
    }

    [Fact]
    public async Task StrangerCannotAddAPluginToAForeignServer()
    {
        var foreign = await world.Carol.Panel.SendFormAsync(PluginRoutes.Prefix, SamplePlugin.Form("Carol's plugin", world.Ids.Server));
        var missing = await world.Carol.Panel.SendFormAsync(PluginRoutes.Prefix, SamplePlugin.Form("Carol's plugin", Guid.NewGuid()));

        foreign.ShouldBe(404, "not_found");
        Assert.Equal(missing.BodyWithoutTraceId(), foreign.BodyWithoutTraceId());
    }

    [Fact]
    public async Task StrangerCannotListThePluginsOfAForeignServer()
    {
        var answer = await world.Carol.Panel.GetAsync(PluginRoutes.Plugins(world.Ids.Server));

        answer.ShouldBe(404, "not_found");
    }

    // the ids are looked for in the whole answer, so nothing else of a list may show them either
    [Theory]
    [InlineData("/groups", "Group")]
    [InlineData("/agent-runs", "AgentRun")]
    [InlineData("/tool-calls/assigned", "ToolCall")]
    [InlineData("/storage-servers", "Server")]
    [InlineData("/plugins", "Plugin")]
    [InlineData("/plugin-installations", "Installation")]
    [InlineData("/plugin-installations/manifest", "Installation")]
    [InlineData("/users", "User")]
    public async Task ListShowsAResourceOnlyToThoseWhoSeeIt(string path, string resource)
    {
        var id = typeof(Ids).GetProperty(resource)!.GetValue(world.Ids)!.ToString()!;

        var seen = await world.AnnasPhone.Caller.GetAsync(path);
        var strangerPanel = await world.Carol.Panel.GetAsync(path);
        var strangerPhone = await world.CarolsPhone.Caller.GetAsync(path);

        seen.ShouldBe(200);
        Assert.Contains(id, seen.Body);
        strangerPanel.ShouldBe(200);
        Assert.DoesNotContain(id, strangerPanel.Body);
        strangerPhone.ShouldBe(200);
        Assert.DoesNotContain(id, strangerPhone.Body);
    }

    [Fact]
    public async Task QuestionAboutARightAnswersForTheCaller()
    {
        var path = AuthorizationRoutes.Check("storage_server", "change_storage_server", world.Ids.Server);

        Assert.Equal("true", (await world.Anna.Panel.GetAsync(path)).Field("allowed"));
        Assert.Equal("false", (await world.Ben.Panel.GetAsync(path)).Field("allowed"));
        Assert.Equal("false", (await world.Carol.Panel.GetAsync(path)).Field("allowed"));
    }

    [Fact]
    public async Task ReaderOfAServerMayInstallItsPlugin()
    {
        var tablet = await world.Host.RegisterDeviceAsync(world.Ben, "Second tablet");

        var answer = await tablet.Caller.PostAsync(InstallationRoutes.Installations, new InstallPluginRequest(world.Ids.Plugin));

        answer.ShouldBe(201);
    }

    // the device keeps what it has, but new code of the plugin comes only to those who may still install it
    [Fact]
    public async Task ReaderWhoLostTheServerCannotMoveToANewRelease()
    {
        var owner = await world.Host.RegisterAccountAsync("dora");
        var reader = await world.Host.RegisterAccountAsync("emil");
        var tablet = await world.Host.RegisterDeviceAsync(reader, "Tablet");
        var serverId = (await owner.Panel.CreateAsync<CreatedResponse>(StorageServerRoutes.StorageServers,
            new RegisterStorageServerRequest("Dora's files", MemoryFileStorage.TypeName, "http://dora.example.test", null))).Id;
        await WaitForRelationsAsync();
        (await owner.Panel.PostAsync(AuthorizationRoutes.Relations,
            new GrantRelationRequest("storage_server", serverId, "reader", "user", Guid.NewGuid()))).ShouldBe(404, "not_found");
        (await owner.Panel.PostAsync(AuthorizationRoutes.Relations,
            new GrantRelationRequest("storage_server", serverId, "reader", "user", reader.Id))).ShouldBe(204);
        var plugin = await owner.Panel.SendFormAsync(PluginRoutes.Prefix, SamplePlugin.Form("Dora's plugin", serverId));
        plugin.ShouldBe(201);
        var pluginId = plugin.Read<CreatedResponse>().Id;
        await WaitForRelationsAsync();
        var (installationId, _) = await tablet.InstallAsync(pluginId);
        (await owner.Panel.SendFormAsync(PluginRoutes.Releases(pluginId), SamplePlugin.Release(SamplePlugin.OtherFile))).ShouldBe(201);
        await WaitForRelationsAsync();
        var path = InstallationRoutes.Installation(installationId);
        var before = await tablet.Caller.GetAsync<InstallationResponse>(path);
        var update = new ChangeInstallationTargetRequest(before.Update!.ReleaseId, before.Update.DocumentationId);
        Assert.NotNull(Assert.Single((await tablet.Caller.GetAsync<ListResponse<InstallationResponse>>(InstallationRoutes.Installations)).Items).Update);

        (await owner.Panel.DeleteAsync(AuthorizationRoutes.RevokeRelation("storage_server", serverId, "reader", "user", reader.Id))).ShouldBe(204);

        (await tablet.Caller.PatchAsync(path, update)).ShouldBe(404, "not_found");
        (await tablet.Caller.PatchAsync(path, update with { TargetReleaseId = before.TargetReleaseId })).ShouldBe(404, "not_found");
        var after = await tablet.Caller.GetAsync<InstallationResponse>(path);
        Assert.Equal(before.TargetReleaseId, after.TargetReleaseId);
        Assert.Null(after.Update);
        Assert.Null(Assert.Single((await tablet.Caller.GetAsync<ListResponse<InstallationResponse>>(InstallationRoutes.Installations)).Items).Update);
        (await tablet.Caller.PutAsync(InstallationRoutes.Settings(installationId), new ChangeInstallationSettingsRequest([]))).ShouldBe(204);

        // with the access back the same request goes through
        (await owner.Panel.PostAsync(AuthorizationRoutes.Relations,
            new GrantRelationRequest("storage_server", serverId, "reader", "user", reader.Id))).ShouldBe(204);
        (await tablet.Caller.PatchAsync(path, update)).ShouldBe(204);
    }

    private Task WaitForRelationsAsync() => world.Host.Modules.WaitForEmptyQueuesAsync(TestContext.Current.CancellationToken);
}
