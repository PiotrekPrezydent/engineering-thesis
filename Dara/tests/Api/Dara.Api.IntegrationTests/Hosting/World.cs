using System.Security.Cryptography;
using Dara.Contracts.Authorization.Requests;
using Dara.Contracts.Authorization.Routes;
using Dara.Contracts.Groups.Requests;
using Dara.Contracts.Groups.Responses;
using Dara.Contracts.Groups.Routes;
using Dara.Contracts.Groups.Values;
using Dara.Contracts.Http;
using Dara.Contracts.Plugins.Requests;
using Dara.Contracts.Plugins.Responses;
using Dara.Contracts.Plugins.Routes;
using Dara.Contracts.Plugins.Values;
using Dara.Testing;

[assembly: AssemblyFixture(typeof(Dara.Api.IntegrationTests.Hosting.World))]

namespace Dara.Api.IntegrationTests.Hosting;

// one running host for every test that does not need its own, with three accounts. Anna has a file server with a plugin
// on both her devices and an agent; her phone owns a group with her laptop and Ben's phone. Ben reads the server and
// asked the agent for a call on Anna's phone, which still waits for its result. Carol has nothing to do with them.
// A test never changes what is here: it only reads, is refused, or makes accounts of its own
public sealed class World : IAsyncLifetime
{
    private HubListener? _phoneOnline;
    private HubListener? _laptopOnline;

    public TestHost Host { get; private set; } = null!;

    public Account Anna { get; private set; } = null!;
    public Device AnnasPhone { get; private set; } = null!;
    public Device AnnasLaptop { get; private set; } = null!;
    public Account Ben { get; private set; } = null!;
    public Device BensPhone { get; private set; } = null!;
    public Account Carol { get; private set; } = null!;
    public Device CarolsPhone { get; private set; } = null!;

    // the ids of what Anna and Ben have
    public Ids Ids { get; private set; } = null!;

    public async ValueTask InitializeAsync()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        Host = await TestHost.StartAsync(cancellationToken);

        Anna = await Host.RegisterAccountAsync("anna");
        AnnasPhone = await Host.RegisterDeviceAsync(Anna, "Phone");
        AnnasLaptop = await Host.RegisterDeviceAsync(Anna, "Laptop");
        Ben = await Host.RegisterAccountAsync("ben");
        BensPhone = await Host.RegisterDeviceAsync(Ben, "Tablet");
        Carol = await Host.RegisterAccountAsync("carol");
        CarolsPhone = await Host.RegisterDeviceAsync(Carol, "Watch");

        var group = await CreateAsync<CreateGroupResponse>(AnnasPhone.Caller, GroupRoutes.Groups, new CreateGroupRequest("Holidays"));
        (await BensPhone.Caller.PostAsync(GroupRoutes.Join(group.GroupId), new JoinGroupRequest(group.JoinCode))).ShouldBe(204);
        (await AnnasLaptop.Caller.PostAsync(GroupRoutes.Join(group.GroupId), new JoinGroupRequest(group.JoinCode))).ShouldBe(204);

        var apiKey = await CreateAsync<AddApiKeyResponse>(Anna.Panel, AgentOwnerRoutes.ApiKeys(Anna.Id), new AddApiKeyRequest("Key", "dev", "not-a-real-key"));
        var configuration = await CreateAsync<AddAgentConfigurationResponse>(Anna.Panel, AgentOwnerRoutes.AgentConfigurations(Anna.Id),
            new SaveAgentConfigurationRequest("Agent", "dev", "dev", null, null, ""));
        (await AnnasPhone.Caller.PutAsync(GroupRoutes.Agent(group.GroupId), new ChooseGroupAgentRequest(configuration.AgentConfigurationId))).ShouldBe(204);

        var serverId = (await CreateAsync<CreatedResponse>(Anna.Panel, StorageServerRoutes.StorageServers,
            new RegisterStorageServerRequest("Files", MemoryFileStorage.TypeName, "http://files.example.test", null))).Id;
        await Host.Modules.WaitForEmptyQueuesAsync(cancellationToken);
        (await Anna.Panel.PostAsync(AuthorizationRoutes.Relations,
            new GrantRelationRequest("storage_server", serverId, "reader", "user", Ben.Id))).ShouldBe(204);

        var file = SamplePlugin.File;
        var upload = await Anna.Panel.SendFormAsync(PluginRoutes.Prefix, SamplePlugin.Form("Randomizer", serverId));
        upload.ShouldBe(201);
        var pluginId = upload.Read<CreatedResponse>().Id;
        await Host.Modules.WaitForEmptyQueuesAsync(cancellationToken);

        var (installationId, release) = await InstallAsync(AnnasPhone, pluginId);
        await InstallAsync(AnnasLaptop, pluginId);
        await Host.Modules.WaitForEmptyQueuesAsync(cancellationToken);

        // the agent gives a call only to a device that is online
        _phoneOnline = await HubListener.ConnectAsync(AnnasPhone.Caller);
        _laptopOnline = await HubListener.ConnectAsync(AnnasLaptop.Caller);
        var message = await CreateAsync<SendGroupMessageResponse>(BensPhone.Caller, GroupRoutes.Messages(group.GroupId),
            new SendGroupMessageRequest(MessageChannels.Agent, "Phone_Randomizer_FlipCoin {}"));
        var runId = message.AgentRunId!.Value;
        await WaitForStatusAsync(runId, AgentRunStatuses.AwaitingApproval);
        (await BensPhone.Caller.PostAsync(AgentRunRoutes.Approve(runId))).ShouldBe(204);

        var call = await Eventually.WaitForAsync(async () =>
            (await AnnasPhone.Caller.GetAsync<ListResponse<AssignedToolCallResponse>>(ToolCallRoutes.Assigned)).Items.SingleOrDefault(), "the call on Anna's phone");
        await Host.Modules.WaitForEmptyQueuesAsync(cancellationToken);

        Ids = new Ids(Anna.Id, AnnasLaptop.Id, apiKey.ApiKeyId, configuration.AgentConfigurationId, group.GroupId, AnnasPhone.Id, runId,
            call.ToolCallId, serverId, pluginId, release.ReleaseId, Convert.ToHexStringLower(SHA256.HashData(file)), installationId);
    }

    public async ValueTask DisposeAsync()
    {
        if (_phoneOnline is not null)
            await _phoneOnline.DisposeAsync();
        if (_laptopOnline is not null)
            await _laptopOnline.DisposeAsync();
        if (Host is not null)
            await Host.DisposeAsync();
    }

    private static async Task<(Guid InstallationId, ManifestEntryResponse Release)> InstallAsync(Device device, Guid pluginId)
    {
        var installationId = (await CreateAsync<CreatedResponse>(device.Caller, InstallationRoutes.Installations,
            new InstallPluginRequest(pluginId))).Id;
        var release = (await device.Caller.GetAsync<ListResponse<ManifestEntryResponse>>(InstallationRoutes.Manifest)).Items
            .Single(e => e.PluginInstallationId == installationId);
        (await device.Caller.PostAsync(InstallationRoutes.Confirm(installationId), new ConfirmInstallationRequest(release.ReleaseId, release.ReleaseHash))).ShouldBe(204);
        return (installationId, release);
    }

    private static async Task<T> CreateAsync<T>(Caller caller, string path, object body)
    {
        var answer = await caller.PostAsync(path, body);
        answer.ShouldBe(201);
        return answer.Read<T>();
    }

    private Task WaitForStatusAsync(Guid runId, string status)
    {
        return Eventually.WaitUntilAsync(async () =>
            (await BensPhone.Caller.GetAsync<AgentRunResponse>(AgentRunRoutes.AgentRun(runId))).Status == status, $"the run to be {status}");
    }
}
