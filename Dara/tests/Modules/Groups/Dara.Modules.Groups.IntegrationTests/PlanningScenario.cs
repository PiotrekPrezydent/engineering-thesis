using Dara.Modules.Groups.Application.AgentOwners.Commands.AddAgentConfiguration;
using Dara.Modules.Groups.Application.AgentOwners.Commands.AddApiKey;
using Dara.Modules.Groups.Application.AgentRuns.Queries.Dtos;
using Dara.Modules.Groups.Application.AgentRuns.Queries.GetAgentRun;
using Dara.Modules.Groups.Application.GroupMessages.Commands.SendGroupMessage;
using Dara.Modules.Groups.Application.GroupMessages.Queries.GetGroupMessages;
using Dara.Modules.Groups.Application.Groups.Commands.ChooseGroupAgent;
using Dara.Modules.Groups.Application.Groups.Commands.CreateGroup;
using Dara.Modules.Groups.Application.Groups.Commands.JoinGroup;
using Dara.Modules.Groups.Application.Groups.Queries.Dtos;
using Dara.Modules.Groups.Application.Groups.Queries.GetGroup;
using Dara.Modules.Groups.Application.Groups.Queries.GetMemberGroups;
using Dara.Modules.Groups.Application.Members.InternalCommands.CreateMember;
using Dara.Modules.Groups.Application.Members.InternalCommands.ReplaceMemberTools;
using Dara.Modules.Groups.Domain.AgentRuns;
using Dara.Modules.Groups.Domain.GroupMessages;
using Dara.Modules.Groups.Domain.Groups;
using Dara.Modules.Groups.Integration.AgentRuns;
using Dara.Modules.Groups.IntegrationTests.Fakes;
using Dara.Modules.Plugins.Integration.Tools;
using Dara.Modules.Plugins.Integration.Types;
using Microsoft.EntityFrameworkCore;
using static Dara.Modules.Groups.IntegrationTests.Fakes.ScriptedPlanningChatClient;

namespace Dara.Modules.Groups.IntegrationTests;

// bob's phone owns the group "Home" with bob's laptop, both connected with tools of one installation; bob's account has a key and
// a configuration of the agent the group uses; eve's phone is in no group
public class PlanningScenario
{
    public const string ApiKey = "test-api-key-not-real-1234567890";
    public const string ModelName = "gemini-test";

    // the names the model sees
    public const string TakePhotoAlias = "BobLaptop_Camera_TakePhoto";
    public const string GetFolderAlias = "BobPhone_Photos_GetFolder";
    public const string SaveFileAlias = "BobPhone_FileTools_SaveFile";

    // photo of the laptop (1), folder of the phone (2), both used by the save on the phone (3)
    public static ScriptedRound[] PhotoPlan =>
    [
        Calls((TakePhotoAlias, """{"quality":90}"""), (GetFolderAlias, "{}")),
        Calls((SaveFileAlias, """{"path":"{{result:2}}/photo.jpg","content":"{{result:1}}"}""")),
        Text("The photo is in {{result:2}}.")
    ];

    public static ToolDto SaveFile() => new("FileTools.SaveFile", "Saves a file",
    [
        new ToolParameterDto("path", "where", new TypeDto("string", false, Pattern: "/.*"), true, null),
        new ToolParameterDto("content", "what", new TypeDto("string", false), true, null)
    ], new TypeDto("boolean", false));

    public static ToolDto GetPhotosFolder() => new("Photos.GetFolder", "Folder of photos", [], new TypeDto("string", false));

    public static ToolDto TakePhoto() => new("Camera.TakePhoto", "Takes a photo with the camera",
        [new ToolParameterDto("quality", "jpeg quality", new TypeDto("integer", false, Minimum: 1, Maximum: 100), false, null)],
        new TypeDto("string", false));

    public Guid GroupId { get; private set; }
    public string JoinCode { get; private set; } = "";
    public Guid BobId { get; } = Guid.NewGuid();
    public Guid EveId { get; } = Guid.NewGuid();
    public Guid PhoneId { get; } = Guid.NewGuid();
    public Guid LaptopId { get; } = Guid.NewGuid();
    public Guid StrangerId { get; } = Guid.NewGuid();
    public Guid ApiKeyId { get; private set; }
    public Guid ConfigurationId { get; private set; }

    public Guid PhoneInstallationId { get; } = Guid.NewGuid();
    public Guid LaptopInstallationId { get; } = Guid.NewGuid();

    public static async Task<PlanningScenario> CreateAsync(GroupsModuleHost host, bool withAgent = true)
    {
        var scenario = new PlanningScenario();
        await AddMemberAsync(host, scenario.PhoneId, scenario.BobId, "Bob-Phone", scenario.PhoneInstallationId, [SaveFile(), GetPhotosFolder()]);
        await AddMemberAsync(host, scenario.LaptopId, scenario.BobId, "Bob-Laptop", scenario.LaptopInstallationId, [TakePhoto()]);
        await AddMemberAsync(host, scenario.StrangerId, scenario.EveId, "Eve-Phone", Guid.NewGuid(), [SaveFile()]);
        host.Connections.Connect(scenario.PhoneId, scenario.LaptopId, scenario.StrangerId);

        scenario.ApiKeyId = await host.ExecuteAsync<AddApiKeyCommand, Guid>(new AddApiKeyCommand(scenario.BobId, "main", "google", ApiKey));
        scenario.ConfigurationId = await host.ExecuteAsync<AddAgentConfigurationCommand, Guid>(
            new AddAgentConfigurationCommand(scenario.BobId, "default", "google", ModelName, scenario.ApiKeyId, null, ""));

        var group = await host.ExecuteAsync<CreateGroupCommand, CreateGroupResult>(new CreateGroupCommand(scenario.PhoneId, "Home"));
        scenario.GroupId = group.GroupId;
        scenario.JoinCode = group.JoinCode;
        await host.ExecuteAsync(new JoinGroupCommand(scenario.GroupId, scenario.LaptopId, scenario.JoinCode));

        if (withAgent)
            await host.ExecuteAsync(new ChooseGroupAgentCommand(scenario.GroupId, scenario.PhoneId, scenario.ConfigurationId));

        // the chat tells who joined a moment later, so without this the message could land among those of the test
        await host.WaitForEmptyQueuesAsync();
        return scenario;
    }

    // the group as the member sees it, null when there is none
    public Task<GroupDto?> GetGroupAsync(GroupsModuleHost host, Guid memberId) => GetGroupAsync(host, GroupId, memberId);

    public static Task<GroupDto?> GetGroupAsync(GroupsModuleHost host, Guid groupId, Guid memberId) =>
        host.QueryAsync<GetGroupQuery, GroupDto?>(new GetGroupQuery(groupId, memberId));

    public Task<List<MemberGroupDto>> GetGroupsAsync(GroupsModuleHost host, Guid memberId) =>
        host.QueryAsync<GetMemberGroupsQuery, List<MemberGroupDto>>(new GetMemberGroupsQuery(memberId));

    // newest first, both channels unless the test names one
    public Task<GroupMessagesPage> GetMessagesAsync(GroupsModuleHost host, MessageChannel? channel = null, string? cursor = null, int limit = 50) =>
        GetMessagesAsync(host, GroupId, channel, cursor, limit);

    public static Task<GroupMessagesPage> GetMessagesAsync(GroupsModuleHost host, Guid groupId, MessageChannel? channel = null, string? cursor = null,
        int limit = 50) => host.QueryAsync<GetGroupMessagesQuery, GroupMessagesPage>(new GetGroupMessagesQuery(groupId, channel?.ToString(), cursor, limit));

    public Task JoinAsync(GroupsModuleHost host, Guid memberId) => host.ExecuteAsync(new JoinGroupCommand(GroupId, memberId, JoinCode));

    public Task<SendGroupMessageResult> SendAsync(GroupsModuleHost host, Guid authorId, MessageChannel channel, string text) =>
        host.ExecuteAsync<SendGroupMessageCommand, SendGroupMessageResult>(new SendGroupMessageCommand(GroupId, authorId, channel.ToString(), text));

    // the phone asks unless the test names another author
    public async Task<Guid> StartRunAsync(GroupsModuleHost host, string prompt = "save a photo", Guid? authorId = null) =>
        (await SendAsync(host, authorId ?? PhoneId, MessageChannel.Agent, prompt)).AgentRunId!.Value;

    public async Task<Guid> PlanAsync(GroupsModuleHost host, string prompt = "save a photo", Guid? authorId = null)
    {
        var runId = await StartRunAsync(host, prompt, authorId);
        await host.Published.WaitForAsync<ExecutionPlanCreatedIntegrationEvent>(e => e.AgentRunId == runId, "the plan");
        return runId;
    }

    // a model that does not call any tool ends the run at once
    public async Task<Guid> AnswerAsync(GroupsModuleHost host, string prompt = "hello", Guid? authorId = null)
    {
        var runId = await StartRunAsync(host, prompt, authorId);
        await host.Published.WaitForAsync<AgentRunEndedIntegrationEvent>(e => e.AgentRunId == runId, "the end of the run");
        return runId;
    }

    // a reader that is no member marks no device as its own
    public static async Task<AgentRunDto> GetRunAsync(GroupsModuleHost host, Guid runId, Guid readerId = default) =>
        (await host.QueryAsync<GetAgentRunQuery, AgentRunDto?>(new GetAgentRunQuery(runId, readerId)))!;

    public async Task<IReadOnlyList<AgentRun>> ReadRunsAsync(GroupsModuleHost host)
    {
        var groupId = new GroupId(GroupId);
        return await host.ReadAsync<IReadOnlyList<AgentRun>>(async readModel => await readModel.Query<AgentRun>()
            .Include(r => r.Plan)
            .ThenInclude(p => p!.Steps)
            .Where(r => r.GroupId == groupId)
            .ToListAsync());
    }

    private static async Task AddMemberAsync(GroupsModuleHost host, Guid memberId, Guid userId, string name, Guid installationId,
        IReadOnlyList<ToolDto> tools)
    {
        await host.ExecuteAsync(new CreateMemberCommand(memberId, userId, "PluginHost", name));
        await host.ExecuteAsync(new ReplaceMemberToolsCommand(memberId, installationId, 1, tools));
    }
}
