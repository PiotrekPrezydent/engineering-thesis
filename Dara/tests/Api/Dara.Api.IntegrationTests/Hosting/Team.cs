using Dara.Contracts.Authorization.Requests;
using Dara.Contracts.Authorization.Routes;
using Dara.Contracts.Groups.Requests;
using Dara.Contracts.Groups.Responses;
using Dara.Contracts.Groups.Routes;
using Dara.Contracts.Groups.Values;
using Dara.Contracts.Http;
using Dara.Contracts.Plugins.Requests;
using Dara.Contracts.Plugins.Routes;
using Dara.Testing;

namespace Dara.Api.IntegrationTests.Hosting;

// a group with an agent and a plugin its members may install. The author owns the group and sends the prompts from the
// panel, the friend is another account
public sealed class Team
{
    // the methods of the plugin
    public const int ToolCount = 4;

    private static readonly string[] EndStatuses =
    [
        AgentRunStatuses.Completed, AgentRunStatuses.Failed, AgentRunStatuses.Cancelled, AgentRunStatuses.Rejected, AgentRunStatuses.PlanGenerationFailed
    ];

    private readonly string _joinCode;

    private Team(TestHost host, Account author, Account friend, CreateGroupResponse group, Guid serverId, Guid pluginId)
    {
        Host = host;
        Author = author;
        Friend = friend;
        GroupId = group.GroupId;
        ServerId = serverId;
        PluginId = pluginId;
        _joinCode = group.JoinCode;
    }

    public TestHost Host { get; }
    public Account Author { get; }
    public Account Friend { get; }
    public Guid GroupId { get; }
    public Guid ServerId { get; }
    public Guid PluginId { get; }

    public static async Task<Team> CreateAsync(TestHost host, string name)
    {
        var author = await host.RegisterAccountAsync($"{name}-author");
        var friend = await host.RegisterAccountAsync($"{name}-friend");

        var group = await author.Panel.CreateAsync<CreateGroupResponse>(GroupRoutes.Groups, new CreateGroupRequest(name));
        var configuration = await author.Panel.CreateAsync<AddAgentConfigurationResponse>(AgentOwnerRoutes.AgentConfigurations(author.Id),
            new SaveAgentConfigurationRequest("Agent", ScriptModel.Name, ScriptModel.Name, null, null, ""));
        await host.Modules.WaitForEmptyQueuesAsync(TestContext.Current.CancellationToken);
        (await author.Panel.PutAsync(GroupRoutes.Agent(group.GroupId), new ChooseGroupAgentRequest(configuration.AgentConfigurationId))).ShouldBe(204);

        var serverId = (await author.Panel.CreateAsync<CreatedResponse>(StorageServerRoutes.StorageServers,
            new RegisterStorageServerRequest("Files", MemoryFileStorage.TypeName, $"http://{name}.example.test", null))).Id;
        await host.Modules.WaitForEmptyQueuesAsync(TestContext.Current.CancellationToken);
        (await author.Panel.PostAsync(AuthorizationRoutes.Relations,
            new GrantRelationRequest("storage_server", serverId, "reader", "user", friend.Id))).ShouldBe(204);
        var upload = await author.Panel.SendFormAsync(PluginRoutes.Prefix, SamplePlugin.Form("Randomizer", serverId));
        upload.ShouldBe(201);
        await host.Modules.WaitForEmptyQueuesAsync(TestContext.Current.CancellationToken);

        return new Team(host, author, friend, group, serverId, upload.Read<CreatedResponse>().Id);
    }

    // one more plugin next to the first one
    public async Task<Guid> UploadPluginAsync(string name, byte[] file)
    {
        var upload = await Author.Panel.SendFormAsync(PluginRoutes.Prefix, SamplePlugin.Form(name, ServerId, file));
        upload.ShouldBe(201);
        await Host.Modules.WaitForEmptyQueuesAsync(TestContext.Current.CancellationToken);
        return upload.Read<CreatedResponse>().Id;
    }

    // a member that speaks http by hand; it is connected as long as the test keeps its listener
    public async Task<Device> AddDeviceAsync(Account account, string name)
    {
        var device = await Host.RegisterDeviceAsync(account, name);
        await JoinAsync(device.Caller);
        await device.InstallAsync(PluginId);
        await WaitForToolsAsync(device.Id, ToolCount);
        return device;
    }

    // a member that runs the client library; its owner installs the plugin in the panel and the library does the rest
    public async Task<(SdkDevice Device, Guid InstallationId)> AddSdkDeviceAsync(Account account, string name)
    {
        var device = await SdkDevice.RegisterAsync(Host, account, name);
        try
        {
            await Host.Modules.WaitForEmptyQueuesAsync(TestContext.Current.CancellationToken);
            var panel = account.Panel.ActingFor(device.Id);
            await JoinAsync(panel);
            var installation = await panel.CreateAsync<CreatedResponse>(InstallationRoutes.Installations, new InstallPluginRequest(PluginId));
            await WaitForToolsAsync(device.Id, ToolCount);
            return (device, installation.Id);
        }
        catch
        {
            await device.DisposeAsync();
            throw;
        }
    }

    public async Task JoinAsync(Caller caller)
    {
        (await caller.PostAsync(GroupRoutes.Join(GroupId), new JoinGroupRequest(_joinCode))).ShouldBe(204);
        await Host.Modules.WaitForEmptyQueuesAsync(TestContext.Current.CancellationToken);
    }

    public async Task<GroupMemberResponse> FindMemberAsync(Guid memberId)
    {
        return (await Author.Panel.GetAsync<GroupResponse>(GroupRoutes.Group(GroupId))).Members.Single(m => m.MemberId == memberId);
    }

    public Task WaitForToolsAsync(Guid memberId, int count)
    {
        return Eventually.WaitUntilAsync(async () => (await FindMemberAsync(memberId)).ToolCount == count, $"{count} tools of {memberId}");
    }

    public async Task<SendGroupMessageResponse> SendAsync(string channel, string text)
    {
        return await Author.Panel.CreateAsync<SendGroupMessageResponse>(GroupRoutes.Messages(GroupId), new SendGroupMessageRequest(channel, text));
    }

    // a prompt of the author, one line per call and one for the answer; ends when the author can decide about the plan
    public async Task<AgentRunResponse> PlanAsync(params string[] lines)
    {
        var message = await SendAsync(MessageChannels.Agent, string.Join('\n', lines));
        return await WaitForRunAsync(message.AgentRunId!.Value, AgentRunStatuses.AwaitingApproval);
    }

    public async Task ApproveAsync(AgentRunResponse run)
    {
        (await Author.Panel.PostAsync(AgentRunRoutes.Approve(run.AgentRunId))).ShouldBe(204);
    }

    public Task<AgentRunResponse> ReadRunAsync(Guid runId) => Author.Panel.GetAsync<AgentRunResponse>(AgentRunRoutes.AgentRun(runId));

    // a run that ended in another way stops the test at once
    public Task<AgentRunResponse> WaitForRunAsync(Guid runId, string status)
    {
        return Eventually.WaitForAsync(async () =>
        {
            var run = await ReadRunAsync(runId);
            if (run.Status == status)
                return run;

            Assert.False(EndStatuses.Contains(run.Status), $"the run ended as {run.Status}: {run.FailureReason ?? run.Answer}");
            return null;
        }, $"the status {status} of the run {runId}");
    }

    // the call of a step that waits for a device without the client library
    public Task<AssignedToolCallResponse> WaitForCallAsync(Device device)
    {
        return Eventually.WaitForAsync(async () =>
            (await device.Caller.GetAsync<ListResponse<AssignedToolCallResponse>>(ToolCallRoutes.Assigned)).Items.SingleOrDefault(), $"a call for {device.Name}");
    }
}
